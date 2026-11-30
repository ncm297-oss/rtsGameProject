using System;
using System.Globalization;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>M6-V20's windowed pictures and cost run for the unit models (not in the scene loop: it needs a window).</summary>
/// <remarks>
/// Pictures: <c>&amp; $env:GODOT --path game --resolution 1600x900 res://tests/ModelShots.tscn -- --look &lt;dir&gt;</c> saves
/// <c>models-40m.png</c>, <c>models-60m.png</c> and <c>models-40m-gray.png</c>: ten Laborers and ten Crossbowmen of player 1
/// (front row) and of player 2 (second row) beside a row of Heavy Infantry (capsules until M6-V21, models since), on a real match's ground and light.
/// Cost: <c>... -- --bench 30 [--vsync off]</c> stages 200 units a side (Laborers and Crossbowmen alternating), sends each
/// side at the other (moving, then fighting) under the default zoom, and prints the frame times (average, 99th percentile,
/// the worst 1 % averaged), draw calls, and nodes and materials per unit; with <c>--placeholder-art</c> the same run on
/// capsules; <c>--per-side N</c> stages N a side (M6-VH7). <c>--skirmish &lt;dir&gt;</c> also saves <c>models-gather-20m.png</c> /
/// <c>-40m.png</c> on a gatherer; <c>--crowd-look &lt;dir&gt;</c> saves <c>models-crowd-20m.png</c> / <c>-40m.png</c>, two
/// groups walking at each other until they fight (M6-VH7: the crowd animation's look). Prints "MODEL SHOTS DONE" and quits.
/// M6-V21: the bench mixes evenly over every type that has a model file (with <c>--placeholder-art</c> the same types as
/// capsules); <c>--types &lt;dir&gt;</c> saves, per model type, <c>type-&lt;id&gt;-40m.png</c> and <c>-20m.png</c>: the type in
/// players 1 and 2's colours beside a Laborer and a capsule type of its faction, facing the camera; <c>--lines &lt;dir&gt;</c>
/// saves <c>lines-40m.png</c> / <c>-20m.png</c>: a Malazan line (Heavy Infantry, Crossbowmen behind) fighting a Whirlwind
/// line (Raiders, Desert Archers behind), taken once the first melee has started.
/// M7-V5: <c>--teblor &lt;dir&gt;</c> (close-ups of each Teblor model type in its clips, the five in a row beside a Heavy
/// Infantry and a Laborer in two colours), <c>--teblor &lt;dir&gt; --teblor-fight</c> (Teblor against Malazan), and
/// <c>--skirmish-faction &lt;id&gt;</c> for <c>--skirmish</c> (a Teblor base gathering); <c>--bench-without &lt;faction id&gt;</c>
/// leaves that faction's model types out of the bench.
/// M6-V24: <c>--compare &lt;dir&gt;</c> saves, per model type, <c>cmp-&lt;id&gt;-front.png</c> / <c>-back.png</c> (a close camera)
/// and <c>-20m</c> / <c>-40m</c> / <c>-60m.png</c> (the match camera): players 1 and 2's figures held at idle's first frame, so
/// two builds' pictures can be diffed pixel by pixel (<c>--compare-only &lt;id&gt;</c> takes one type).
/// M6-V25: <c>--figures &lt;dir&gt;</c> [<c>--figures-faction &lt;id&gt;</c>] [<c>--figures-types &lt;id,id&gt;</c>]: per faction (Malazan
/// and Whirlwind by default) close-ups of the named types in their clips (the cast too for a type with an ability) and the
/// row of every model type of the faction in two players' colours (<c>figures-&lt;faction&gt;-40m.png</c>, <c>-20m.png</c>,
/// <c>-40m-gray.png</c>).
/// M6-V26: <c>--bench-buildings N</c> adds N finished buildings to the bench before the fight, the building types that have a
/// model file taken in turn (the count of types read from the files, as the figures'), packed in rows north and south of
/// the two crowds and owned by the two sides in turn; <c>--building-boxes</c> draws them as today's boxes (the same window's
/// comparison; the figures stay models); <c>--bench-zoom Z</c> sets the camera distance (default 40 m). The run prints how
/// many of the buildings are on screen (at the start and the end); <c>--bench-shot &lt;png&gt;</c> saves the first measured frame.
/// M6-V30: <c>--bench-building-types &lt;id,id&gt;</c> keeps only the named building types (one type's models against its boxes).
/// M6-V33: the bench's crowd is the skinned figure types only (a model file with a skeleton), so its mix is the one before
/// the rigid Catapult; <c>--bench-rigid N</c> puts N rigid model units (the types whose file has no skeleton, in turn) among
/// the crowd in place of figures, spread evenly over both sides.
/// M6-V34: <c>--bench-ramp N</c> also stands N rigid model units (the rigid types in turn) on the map's ramp cells, held out of
/// the fight, so each frame tilts N machines to the slope (<see cref="UnitViews.GroundPlane"/>).
/// M6-VH11: <c>--bench-flat N</c>, that row's pair: N rigid model units held on open flat ground (no ramp within 4 cells).
/// M6-V35: <c>--bench-firing N</c> stands N of the rigid model types that throw a shot (the Catapult) beside the crowd, half a
/// side, in a line 15 m north and south of its middle, held, each throwing at the enemy crowd once in range and kept alive
/// (its hp written back each frame), so the bench draws N machines swinging their arms, their stones and their wrecks never.
/// M6-V36: <c>--bench-ram N</c> stands N of the rigid model types that batter buildings (the Battering Ram) beside the crowd, each
/// at its own building of the second side (that faction's sturdiest type, which outlasts a 30 s run against one machine), in
/// rows north and south of the crowd (24 m out and further, the nearest places a building fits first), kept alive, so the
/// bench draws N logs swinging on their ropes.
/// </remarks>
public partial class ModelShots : Node
{
    private Match _match = null!;
    private Simulation _sim = null!;
    private RtsCamera _camera = null!;
    private UnitViews _views = null!;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        string? look = Arg(args, "--look");
        string? bench = Arg(args, "--bench");
        string? skirmish = Arg(args, "--skirmish");
        string? crowd = Arg(args, "--crowd-look");
        string? typeShots = Arg(args, "--types");
        string? lines = Arg(args, "--lines");
        string? teblor = Arg(args, "--teblor");
        string? compare = Arg(args, "--compare");
        string? figures = Arg(args, "--figures");
        try
        {
            DataLoadResult loaded = DataLoader.LoadAll(ProjectSettings.GlobalizePath("res://data"));
            GameData data = loaded.Data!;
            _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
            AddChild(_match);
            // M6-V26: the bench's buildings as boxes (the figures stay what --placeholder-art says).
            if (Array.IndexOf(args, "--building-boxes") >= 0) BuildingViews.UseModels = false;
            string vsync = Arg(args, "--vsync") ?? "on";
            // The pictures stand still (no combat); the cost run fights.
            var flags = new System.Collections.Generic.List<string> { "--seed", "1", "--units", "0", "--no-bases", "--no-fog", "--mute", "--no-hud", "--vsync", vsync };
            if (look != null || typeShots != null || compare != null || figures != null || (teblor != null && Array.IndexOf(args, "--teblor-fight") < 0)) flags.Add("--no-combat");
            // The real skirmish start: a Town Hall and the starting workers a side, the fog, an AI seat; Malazan for slot 1
            // unless --skirmish-faction names another (M7-V5: teblor).
            if (skirmish != null) flags = new System.Collections.Generic.List<string> { "--skirmish", "--seed", "1", "--faction", "1", Arg(args, "--skirmish-faction") ?? "malazan", "--mute" };
            _match.Start(data, LaunchOptions.Parse(flags.ToArray()));
            _sim = _match.GetNode<SimRunner>("SimRunner").Simulation!;
            _camera = _match.GetNode<RtsCamera>("RtsCamera");
            _camera.EdgePanEnabled = false;
            _views = _match.GetNode<UnitViews>("World3D/UnitViews");
            while (_sim.TickNumber < 3) await Frames(1);
            if (look != null) await Look(data, look);
            if (bench != null) await Bench(data, double.Parse(bench, CultureInfo.InvariantCulture));
            if (skirmish != null) await Skirmish(data, skirmish);
            if (crowd != null) await CrowdLook(data, crowd);
            if (typeShots != null) await TypeShots(data, typeShots);
            if (lines != null) await Lines(data, lines);
            if (teblor != null) await TeblorShots(data, teblor);
            if (compare != null) await CompareShots(data, compare);
            if (figures != null) await FigureShots(data, figures);
        }
        catch (Exception ex)
        {
            GD.Print($"MODEL SHOTS FAIL: {ex}");
        }
        GD.Print("MODEL SHOTS DONE");
        GetTree().Quit();
    }

    private async Task Look(GameData data, string dir)
    {
        int laborer = data.FindUnit("malazan_laborer"), xbow = data.FindUnit("malazan_crossbowman"), heavy = data.FindUnit("malazan_heavy_infantry");
        NVector2 c = Centre() + new NVector2(0f, -4f);
        for (int p = 0; p < 2; p++)
        {
            for (int k = 0; k < 10; k++)
            {
                Spawn(p, laborer, c + new NVector2(-16f + k * 1.4f, p * 4f));
                Spawn(p, xbow, c + new NVector2(1f + k * 1.4f, p * 4f));
            }
            for (int k = 0; k < 5; k++) Spawn(p, heavy, c + new NVector2(-16f + k * 2f + p * 10f, 8f));
        }
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 4) await Frames(1);
        // Everyone turns to face the camera (+y is down the screen) with a step toward it, then stands.
        for (int i = 0; i < _sim.World.Units.Capacity; i++)
            if (_sim.World.Units.Alive[i]) _sim.Enqueue(Command.Move(_sim.World.Units.Owner[i], new EntityHandle(i, _sim.World.Units.Generation[i]), _sim.World.Units.Position[i] + new NVector2(0f, 0.6f)));
        at = _sim.TickNumber;
        while (_sim.TickNumber < at + 40) await Frames(1);
        _camera.SetFocus(c.X, c.Y + 4f);
        foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MaxZoom, CameraLimits.MinZoom })
        {
            _camera.SetZoom(zoom);
            await Frames(10);
            Image img = GetViewport().GetTexture().GetImage();
            string name = $"models-{zoom:0}m";
            img.SavePng(System.IO.Path.Combine(dir, name + ".png"));
            GD.Print($"saved {name}.png ({img.GetWidth()} x {img.GetHeight()})");
            if (zoom != CameraLimits.DefaultZoom) continue;
            for (int y = 0; y < img.GetHeight(); y++)
                for (int x = 0; x < img.GetWidth(); x++)
                {
                    Color px = img.GetPixel(x, y);
                    float l = 0.2126f * px.R + 0.7152f * px.G + 0.0722f * px.B;
                    img.SetPixel(x, y, new Color(l, l, l));
                }
            img.SavePng(System.IO.Path.Combine(dir, name + "-gray.png"));
        }
    }

    private async Task Bench(GameData data, double seconds)
    {
        // M6-V21: mixed evenly over every type with a model file (the same types as capsules with --placeholder-art).
        int[] types = ModelFileTypes(data);
        // M6-V33: the crowd is the figures; --bench-rigid N swaps N of them for the rigid models (the Catapult).
        var probe = new UnitModels(data, new uint[] { 0xC03030 });
        int[] rigid = Array.FindAll(types, t => probe.IsRigid(t));
        types = Array.FindAll(types, t => !probe.IsRigid(t));
        int rigidCount = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-rigid") ?? "0", CultureInfo.InvariantCulture);
        // M7-V5: --bench-without <faction id> leaves that faction's model types out (M6-V21's six types against all eleven
        // in one window: the base against the head).
        string? without = Arg(OS.GetCmdlineUserArgs(), "--bench-without");
        if (without != null) types = Array.FindAll(types, t => data.Factions[data.Units[t].Faction].Key != without);
        GD.Print($"bench: types {string.Join(' ', Array.ConvertAll(types, t => data.Units[t].Key))}");
        NVector2 c = Centre();
        // --per-side N (M6-VH7): 500 gives BUG-1321's 1,000-unit run.
        int perSide = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--per-side") ?? "200", CultureInfo.InvariantCulture);
        const int columns = 20;
        int every = rigidCount > 0 && rigid.Length > 0 ? Math.Max(1, 2 * perSide / rigidCount) : 0, rigidPlaced = 0;
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < perSide; k++)
            {
                float side = p == 0 ? -1f : 1f;
                int type = types[(k + p * (types.Length / 2)) % types.Length];
                if (every > 0 && rigidPlaced < rigidCount && (p * perSide + k) % every == every / 2) type = rigid[rigidPlaced++ % rigid.Length];
                Spawn(p, type, c + new NVector2(side * (14f + (k / columns) * 1.3f), (k % columns - columns / 2) * 1.3f));
            }
        if (rigidCount > 0) GD.Print($"bench: {rigidPlaced} rigid model units ({string.Join(' ', Array.ConvertAll(rigid, t => data.Units[t].Key))}) among the {2 * perSide}");
        // M6-V34: --bench-ramp N stands N rigid model units (the rigid types in turn, the two sides in turn) on the map's ramp
        // cells, one a cell in map order, held there, so each frame tilts N machines to the slope; they stay out of the fight.
        int rampCount = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-ramp") ?? "0", CultureInfo.InvariantCulture);
        var held = new System.Collections.Generic.HashSet<int>();
        if (rampCount > 0 && rigid.Length > 0) await PlaceRampMachines(data, rigid, rampCount, held);
        // M6-VH11: --bench-flat N, the ramp row's pair: N rigid units standing on open flat ground (no ramp within 4 cells), one
        // a cell in map order, held, so the two rows differ only in the tilt.
        int flatCount = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-flat") ?? "0", CultureInfo.InvariantCulture);
        if (flatCount > 0 && rigid.Length > 0) await PlaceRampMachines(data, rigid, flatCount, held, flat: true);
        // M6-V35: --bench-firing N, the machines that throw (a rigid type whose attack fires a projectile) beside the crowd.
        int firingCount = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-firing") ?? "0", CultureInfo.InvariantCulture);
        int[] throwers = Array.FindAll(rigid, t => data.Units[t].Attack.ProjectileTypeId >= 0);
        var firing = new System.Collections.Generic.List<int>();
        if (firingCount > 0 && throwers.Length > 0)
        {
            // The crowd's spawns land first, so only the machines placed here are held and kept alive.
            long t1 = _sim.TickNumber;
            while (_sim.TickNumber < t1 + 2) await Frames(1);
            var before = new bool[_sim.World.Units.Capacity];
            for (int i = 0; i < before.Length; i++) before[i] = _sim.World.Units.Alive[i];
            int perLine = (firingCount + 1) / 2;
            for (int k = 0; k < firingCount; k++)
            {
                int p = k % 2, along = k / 2;
                Spawn(p, throwers[k % throwers.Length], c + new NVector2(-19f + along * (38f / Math.Max(1, perLine - 1)), p == 0 ? -15f : 15f));
            }
            long t0 = _sim.TickNumber;
            while (_sim.TickNumber < t0 + 2) await Frames(1);
            for (int i = 0; i < before.Length; i++)
            {
                if (!_sim.World.Units.Alive[i] || before[i]) continue;
                firing.Add(i);
                held.Add(i);
                _sim.Enqueue(Command.HoldPosition(_sim.World.Units.Owner[i], new EntityHandle(i, _sim.World.Units.Generation[i])));
            }
            GD.Print($"bench: {firing.Count} throwing machines ({string.Join(' ', Array.ConvertAll(throwers, t => data.Units[t].Key))}) held 15 m north and south of the crowd, kept alive");
        }
        // M6-V36: --bench-ram N, the machines that batter (a rigid type whose attack takes buildings only) beside the crowd.
        int ramCount = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-ram") ?? "0", CultureInfo.InvariantCulture);
        int[] batterers = Array.FindAll(rigid, t => data.Units[t].Attack.Targets == AttackTargets.Buildings);
        if (ramCount > 0 && batterers.Length > 0) await PlaceBatterers(data, c, batterers, ramCount, firing, held);
        bool IsHeld(int slot) => held.Contains(slot);
        // M6-V26: the bench's buildings round the crowds, on the ground the bench camera shows.
        int buildings = int.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-buildings") ?? "0", CultureInfo.InvariantCulture);
        float benchZoom = float.Parse(Arg(OS.GetCmdlineUserArgs(), "--bench-zoom") ?? CameraLimits.DefaultZoom.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        if (buildings > 0)
        {
            _camera.SetZoom(benchZoom);
            _camera.SetFocus(c.X, c.Y);
            await Frames(2);
            PlaceBenchBuildings(data, c, buildings, perSide);
        }
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 4) await Frames(1);
        UnitStore u = _sim.World.Units;
        int alive = 0;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i]) continue;
            alive++;
            if (IsHeld(i)) continue;
            _sim.Enqueue(Command.AttackMove(u.Owner[i], new EntityHandle(i, u.Generation[i]), c + new NVector2(u.Owner[i] == 0 ? 30f : -30f, 0f)));
        }
        _camera.SetZoom(benchZoom);
        _camera.SetFocus(c.X, c.Y);
        await Frames(30);
        if (buildings > 0) PrintBenchBuildings(data);
        // M6-V26: --bench-shot <png> saves the first measured frame (what the bench draws).
        if (Arg(OS.GetCmdlineUserArgs(), "--bench-shot") is string benchShot) GetViewport().GetTexture().GetImage().SavePng(benchShot);
        // Cost split (measure only): --no-anim stops every model's AnimationPlayer (skinning of a still pose stays), and
        // --no-model-shadows takes the models out of the shadow pass.
        string[] args = OS.GetCmdlineUserArgs();
        bool noAnim = Array.IndexOf(args, "--no-anim") >= 0, noShadows = Array.IndexOf(args, "--no-model-shadows") >= 0;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (noAnim && _views.AnimatorOf(i) is AnimationPlayer a) a.Active = false;
            if (noShadows && _views.ModelMeshOf(i) is MeshInstance3D m) m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        if (noAnim || noShadows) GD.Print($"bench: split{(noAnim ? " --no-anim" : "")}{(noShadows ? " --no-model-shadows" : "")}");
        var stats = new FrameTimeStats();
        // M6-VH7: the whole run's average falls as the units die (two thirds by the end); the full-crowd figure is the
        // frames while at least 90 % of them live.
        var full = new FrameTimeStats();
        ulong last = Time.GetTicksUsec(), end = last + (ulong)(seconds * 1e6);
        long drawCalls = 0, objects = 0, frames = 0;
        int attacking = 0;
        long shotsDrawn = 0, ramSwinging = 0;
        var shotViews = _match.GetNode<ProjectileViews>("World3D/ProjectileViews");
        while (Time.GetTicksUsec() < end)
        {
            await Frames(1);
            // M6-V35: the throwing machines kept alive (their hp written back), so N keep firing the whole run.
            foreach (int i in firing) if (u.Alive[i]) u.Hp[i] = _sim.World.MaxHp(i);
            shotsDrawn += shotViews.ShownLobs;
            foreach (int i in _rams) if (u.Alive[i] && _views.ShownSwing(i) > 0f) ramSwinging++;
            ulong now = Time.GetTicksUsec();
            stats.Add((now - last) / 1000.0);
            if (u.Count * 10 >= alive * 9) full.Add((now - last) / 1000.0);
            last = now;
            drawCalls += (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            objects += (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame);
            frames++;
            for (int i = 0; i < u.Capacity && attacking == 0; i++) if (u.Alive[i] && u.State[i] == UnitState.Attacking) attacking = (int)frames;
        }
        // The worst 1 %: the mean of the slowest frames, from the histogram's percentile walk.
        double worst1 = 0;
        for (int k = 0; k < 10; k++) worst1 += stats.Percentile(0.99 + k * 0.001);
        worst1 /= 10;
        int model = -1, capsule = -1;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i] || _views.ViewOf(i) == null) continue;
            if (_views.ModelOf(i) != null && model < 0) model = i;
            if (_views.ModelOf(i) == null && capsule < 0) capsule = i;
        }
        int still = 0;
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) still++;
        GD.Print($"bench: models {(UnitViews.UseModels ? "on" : "off (--placeholder-art)")}, {alive} units ({still} alive at the end), {frames} frames in {seconds} s, first attack at frame {attacking}");
        GD.Print($"bench: frame ms average {stats.Average:F2} ({1000.0 / Math.Max(stats.Average, 1e-3):F0} FPS), p99 {stats.Percentile(0.99):F2}, worst 1% {worst1:F2}, worst {stats.Worst:F2}");
        double fullWorst1 = 0;
        for (int k = 0; k < 10; k++) fullWorst1 += full.Percentile(0.99 + k * 0.001);
        GD.Print($"bench: while >= 90% alive ({full.Count} frames): frame ms average {full.Average:F2} ({1000.0 / Math.Max(full.Average, 1e-3):F0} FPS), worst 1% {fullWorst1 / 10:F2}");
        GD.Print($"bench: draw calls / frame {drawCalls / Math.Max(frames, 1)}, objects / frame {objects / Math.Max(frames, 1)}");
        if (firing.Count > _rams.Count)
        {
            int standing = 0;
            foreach (int i in firing) if (u.Alive[i] && !_rams.Contains(i)) standing++;
            GD.Print($"bench: throwing machines alive at the end {standing} of {firing.Count - _rams.Count}; lobs drawn {shotsDrawn / (double)Math.Max(frames, 1):F1} a frame on average");
        }
        if (_rams.Count > 0)
        {
            int standing = 0;
            foreach (int b in _ramBuildings) if (_sim.World.Buildings.Alive[b]) standing++;
            GD.Print($"bench: battering machines {_rams.Count}; a log away from rest on {ramSwinging / (double)Math.Max(frames, 1):F1} of them a frame on average; their buildings standing at the end {standing} of {_ramBuildings.Count}");
        }
        if (model >= 0) GD.Print($"bench: a model unit has {Nodes(_views.ViewOf(model)!)} nodes, {_views.ModelMeshOf(model)!.Mesh.GetSurfaceCount()} surfaces (materials), skeleton bones 65");
        if (capsule >= 0) GD.Print($"bench: a capsule unit has {Nodes(_views.ViewOf(capsule)!)} nodes, 1 surface");
        GD.Print($"bench: crowd animation (M6-VH7) last frame: {_views.Crowd.AdvancedLastFrame} of {_views.Crowd.EligibleLastFrame} shown players advanced ({CrowdAnimator.FullRateCount} nearest every frame, the rest 1 frame in {CrowdAnimator.StaggerFrames})");
        GD.Print($"bench: unit views {_views.NodeCount} slot nodes, {_views.ModelNodeCount} model instances, team materials {_views.Models?.TeamMaterialCount ?? 0}");
        if (buildings > 0) PrintBenchBuildings(data); // at the end: the buildings the fight razed are gone
    }

    // M6-V36: `count` battering machines of the first side, each at its own building of the second side (that side's faction's
    // sturdiest type, so none falls to its machine inside a 30 s run), in rows north and south of the crowd (24 m out and further,
    // the nearest places a building fits first), just off the building's east wall; kept alive with the throwers (`kept`), held
    // out of the crowd's orders.
    private async Task PlaceBatterers(GameData data, NVector2 c, int[] batterers, int count, System.Collections.Generic.List<int> kept, System.Collections.Generic.HashSet<int> held)
    {
        World w = _sim.World;
        const float cs = Rts.Sim.Map.MapConstants.CellSize;
        int faction = w.Config.Seats[1].Faction, type = -1;
        for (int b = 0; b < data.Buildings.Length; b++)
            if (data.Buildings[b].Faction == faction && (type < 0 || data.Buildings[b].Hp > data.Buildings[type].Hp)) type = b;
        BuildingDef def = data.Buildings[type];
        float wide = def.FootprintWidth * cs, deep = def.FootprintHeight * cs;
        var bBefore = new bool[w.Buildings.Capacity];
        for (int i = 0; i < bBefore.Length; i++) bBefore[i] = w.Buildings.Alive[i];
        // Candidate centres in rows north and south of the crowd (24 m out and further, a row's depth apart), nearest first; a
        // round asks for the ones still missing where a building fits now, until `count` stand or none is left.
        var spots = new System.Collections.Generic.List<NVector2>();
        for (int row = 0; row < 8; row++)
            for (int col = -6; col <= 6; col++)
                foreach (float side in new[] { 1f, -1f })
                    spots.Add(c + new NVector2(col * (wide + 3f), side * (24f + row * (deep + 4f))));
        spots.Sort((a, b) => NVector2.DistanceSquared(a, c).CompareTo(NVector2.DistanceSquared(b, c)));
        int next = 0, standing = 0;
        while (standing < count && next < spots.Count)
        {
            for (int asked = 0; asked < count - standing && next < spots.Count; next++)
            {
                NVector2 anchor = spots[next] - new NVector2(wide, deep) / 2f + new NVector2(0.5f, 0.5f);
                if (!w.NavGrid.WorldToCell(anchor, out int ax, out int ay) || !w.Buildings.Fits(type, ay * w.NavGrid.Width + ax)) continue;
                _sim.Enqueue(Command.SpawnBuilding(1, type, anchor));
                asked++;
            }
            long t1 = _sim.TickNumber;
            while (_sim.TickNumber < t1 + 2) await Frames(1);
            standing = 0;
            for (int i = 0; i < w.Buildings.Capacity; i++) if (w.Buildings.Alive[i] && !bBefore[i]) standing++;
        }
        var buildings = new System.Collections.Generic.List<int>();
        for (int i = 0; i < w.Buildings.Capacity && buildings.Count < count; i++) if (w.Buildings.Alive[i] && !bBefore[i]) buildings.Add(i);
        var uBefore = new bool[w.Units.Capacity];
        for (int i = 0; i < uBefore.Length; i++) uBefore[i] = w.Units.Alive[i];
        for (int k = 0; k < buildings.Count; k++)
        {
            int b = buildings[k], type0 = batterers[k % batterers.Length];
            float east = (w.Buildings.Cell[b] % w.NavGrid.Width) * cs + wide, mid = (w.Buildings.Cell[b] / w.NavGrid.Width) * cs + deep / 2f;
            Spawn(0, type0, new NVector2(east + data.Units[type0].Radius + 0.3f, mid));
        }
        long t0 = _sim.TickNumber;
        while (_sim.TickNumber < t0 + 2) await Frames(1);
        int placed = 0;
        for (int i = 0; i < w.Units.Capacity; i++)
        {
            if (!w.Units.Alive[i] || uBefore[i]) continue;
            // Its own building: the nearest.
            int best = -1;
            float bestD = float.MaxValue;
            foreach (int b in buildings)
            {
                var at = new NVector2((w.Buildings.Cell[b] % w.NavGrid.Width) * cs + wide / 2f, (w.Buildings.Cell[b] / w.NavGrid.Width) * cs + deep / 2f);
                float d = NVector2.DistanceSquared(at, w.Units.Position[i]);
                if (d < bestD) (bestD, best) = (d, b);
            }
            if (best < 0) continue;
            _sim.Enqueue(Command.Attack(0, new EntityHandle(i, w.Units.Generation[i]), new EntityHandle(best, w.Buildings.Generation[best]), true));
            kept.Add(i);
            held.Add(i);
            _rams.Add(i);
            placed++;
        }
        GD.Print($"bench: {placed} battering machines ({string.Join(' ', Array.ConvertAll(batterers, t => data.Units[t].Key))}) at {buildings.Count} {def.Key} ({def.Hp} hp) in rows north and south of the crowd, kept alive");
        _ramBuildings = buildings;
    }

    // M6-V36: the battering machines and their buildings (--bench-ram), for the run's report.
    private readonly System.Collections.Generic.List<int> _rams = new();
    private System.Collections.Generic.List<int> _ramBuildings = new();

    // M6-V34: `count` rigid units on the map's ramp cells (one a cell, passable, in map order), the types and sides in turn,
    // each held (it never leaves the ramp); prints how many are drawn tilted after a frame.
    private async Task PlaceRampMachines(GameData data, int[] rigid, int count, System.Collections.Generic.HashSet<int> held, bool flat = false)
    {
        World w = _sim.World;
        UnitStore u = w.Units;
        Rts.Sim.Map.NavGrid g = w.NavGrid;
        // The crowd's spawns land first, so only the machines placed here are held.
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 2) await Frames(1);
        var before = new bool[u.Capacity];
        for (int i = 0; i < u.Capacity; i++) before[i] = u.Alive[i];
        int placed = 0;
        for (int y = 2; y < g.Height - 2 && placed < count; y++)
            for (int x = 2; x < g.Width - 2 && placed < count; x++)
            {
                if (!g.IsPassable(x, y)) continue;
                if (flat ? !LevelAround(w.Heightmap, g, x, y) : !w.Heightmap.IsRamp(x, y)) continue;
                Spawn(placed % 2, rigid[placed % rigid.Length], g.CellCenter(x, y));
                placed++;
            }
        at = _sim.TickNumber;
        while (_sim.TickNumber < at + 2) await Frames(1);
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i] || before[i]) continue;
            held.Add(i);
            _sim.Enqueue(Command.HoldPosition(u.Owner[i], new EntityHandle(i, u.Generation[i])));
        }
        await Frames(2);
        int tilted = 0;
        foreach (int i in held) if (_views.ShownTilt(i) != Vector3.Zero) tilted++;
        GD.Print($"bench: {held.Count} rigid model units standing on {(flat ? "flat ground" : "ramp cells")} ({placed} placed), {tilted} drawn tilted");
    }

    // M6-VH11: cell (x, y) and its eight neighbours open and on one level, and no ramp cell within 4 cells (a flat stand for
    // --bench-flat; a scan of its own, so the flag runs on a base clone too).
    private static bool LevelAround(Rts.Sim.Map.Heightmap hm, Rts.Sim.Map.NavGrid g, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (!g.IsPassable(x + dx, y + dy) || hm.LevelAt(x + dx, y + dy) != hm.LevelAt(x, y)) return false;
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
                if ((uint)(x + dx) < (uint)hm.Width && (uint)(y + dy) < (uint)hm.Height && hm.IsRamp(x + dx, y + dy)) return false;
        return true;
    }

    // The local player's starting workers sent to work as a player would: the first half to the nearest gold mine, the
    // rest to the nearest tree; then one picture of the base under the match camera, gathering under way.
    private async Task Skirmish(GameData data, string dir)
    {
        World w = _sim.World;
        UnitStore u = w.Units;
        ResourceStore r = w.Resources;
        int player = SelectionController.LocalPlayer, workers = 0, total = 0;
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && u.Owner[i] == player) total++;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i] || u.Owner[i] != player) continue;
            ResourceKind want = workers++ < (total + 1) / 2 ? ResourceKind.Gold : ResourceKind.Wood;
            NVector2 best = default;
            float bestD = float.MaxValue;
            for (int k = 0; k < r.Capacity; k++)
            {
                if (!r.Alive[k] || data.Resources[r.TypeId[k]].Resource != want) continue;
                var at = new NVector2(r.Cell[k] % w.Heightmap.Width + 0.5f, r.Cell[k] / w.Heightmap.Width + 0.5f) * Rts.Sim.Map.MapConstants.CellSize;
                float d = NVector2.DistanceSquared(at, u.Position[i]);
                if (d < bestD) (bestD, best) = (d, at);
            }
            if (bestD < float.MaxValue) _sim.Enqueue(Command.Gather(player, new EntityHandle(i, u.Generation[i]), best));
        }
        long start = _sim.TickNumber;
        while (_sim.TickNumber < start + 20 * 20) await Frames(1);
        var states = new int[8];
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && u.Owner[i] == player) states[(int)u.State[i]]++;
        GD.Print($"skirmish: {workers} workers sent; states idle {states[0]} moving {states[1]} gathering {states[2]} returning {states[3]}");
        Image img = GetViewport().GetTexture().GetImage();
        img.SavePng(System.IO.Path.Combine(dir, "models-skirmish.png"));
        GD.Print("saved models-skirmish.png");
        // M6-VH7: the gatherers close up, at 20 m and 40 m, under the crowd animation schedule.
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i] || u.Owner[i] != player || u.State[i] != UnitState.Gathering) continue;
            _camera.SetFocus(u.Position[i].X, u.Position[i].Y);
            break;
        }
        await Shots(dir, "models-gather");
    }

    // M6-VH7: walking and attacking figures at 20 m and 40 m (the crowd animation's look): 20 Laborers and 20 Crossbowmen a
    // side (80: more than the 48 animated every frame), 26 m apart, attack-moved at each other; the pictures once the first fights have started.
    private async Task CrowdLook(GameData data, string dir)
    {
        int[] types = { data.FindUnit("malazan_laborer"), data.FindUnit("malazan_crossbowman") };
        NVector2 c = Centre();
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 40; k++)
                Spawn(p, types[k % 2], c + new NVector2((p == 0 ? -1f : 1f) * (13f + (k / 8) * 1.4f), (k % 8 - 4) * 1.4f));
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 4) await Frames(1);
        UnitStore u = _sim.World.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i]) _sim.Enqueue(Command.AttackMove(u.Owner[i], new EntityHandle(i, u.Generation[i]), c + new NVector2(u.Owner[i] == 0 ? 20f : -20f, 0f)));
        int attacking = 0;
        for (int t = 0; t < 20 * 20 && attacking < 4; t++)
        {
            long now = _sim.TickNumber;
            while (_sim.TickNumber == now) await Frames(1);
            attacking = 0;
            for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && u.State[i] == UnitState.Attacking) attacking++;
        }
        var states = new int[8];
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) states[(int)u.State[i]]++;
        GD.Print($"crowd look: moving {states[(int)UnitState.Moving]} attacking {states[(int)UnitState.Attacking]} idle {states[(int)UnitState.Idle]}");
        _camera.SetFocus(c.X, c.Y);
        await Shots(dir, "models-crowd");
    }

    // M6-V21: the types whose model file exists, in type order (independent of --placeholder-art).
    private static int[] ModelFileTypes(GameData data)
    {
        var list = new System.Collections.Generic.List<int>();
        for (int t = 0; t < data.Units.Length; t++) if (ResourceLoader.Exists(UnitModels.PathFor(data.Units[t].Model))) list.Add(t);
        return list.ToArray();
    }

    // M6-V21: per model type, a row facing the camera: the type for player 1 and player 2, a Laborer and the first capsule
    // type of the type's faction; pictures at the default zoom (40 m) and the closest (20 m).
    private async Task TypeShots(GameData data, string dir)
    {
        int laborer = data.FindUnit("malazan_laborer");
        UnitStore u = _sim.World.Units;
        foreach (int type in ModelFileTypes(data))
        {
            for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) u.Free(new EntityHandle(i, u.Generation[i]));
            int capsule = -1;
            for (int t = 0; t < data.Units.Length && capsule < 0; t++)
                if (data.Units[t].Faction == data.Units[type].Faction && !_views.DrawsModel(t)) capsule = t;
            NVector2 c = Centre();
            Spawn(0, type, c + new NVector2(-2.4f, -3f));
            Spawn(1, type, c + new NVector2(-0.8f, -3f));
            Spawn(0, laborer, c + new NVector2(0.8f, -3f));
            if (capsule >= 0) Spawn(0, capsule, c + new NVector2(2.4f, -3f));
            long at = _sim.TickNumber;
            while (_sim.TickNumber < at + 4) await Frames(1);
            // Everyone walks 3 m toward the camera (+y is down the screen), so each ends facing it, then stands.
            for (int i = 0; i < u.Capacity; i++)
                if (u.Alive[i]) _sim.Enqueue(Command.Move(u.Owner[i], new EntityHandle(i, u.Generation[i]), u.Position[i] + new NVector2(0f, 3f)));
            at = _sim.TickNumber;
            while (_sim.TickNumber < at + 40) await Frames(1);
            _camera.SetFocus(c.X, c.Y);
            foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MinZoom })
            {
                _camera.SetZoom(zoom);
                await Frames(10);
                string name = $"type-{data.Units[type].Key}-{zoom:0}m.png";
                GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, name));
                GD.Print($"saved {name}: {data.Units[type].Key} p1 / p2, {data.Units[laborer].Key}, {(capsule >= 0 ? data.Units[capsule].Key : "no capsule")}");
            }
        }
    }

    // M6-V21: a Malazan line fighting a Whirlwind line: 8 Heavy Infantry with 6 Crossbowmen behind (player 1) against 8
    // Raiders with 6 Desert Archers behind (player 2), attack-moved at each other; the pictures once 4 melee units fight.
    private async Task Lines(GameData data, string dir)
    {
        int heavy = data.FindUnit("malazan_heavy_infantry"), xbow = data.FindUnit("malazan_crossbowman");
        int raider = data.FindUnit("whirlwind_raider"), archer = data.FindUnit("whirlwind_desert_archer");
        NVector2 c = Centre();
        for (int k = 0; k < 8; k++)
        {
            Spawn(0, heavy, c + new NVector2(-9f, (k - 3.5f) * 1.3f));
            Spawn(1, raider, c + new NVector2(9f, (k - 3.5f) * 1.3f));
            if (k < 6)
            {
                Spawn(0, xbow, c + new NVector2(-12f, (k - 2.5f) * 1.4f));
                Spawn(1, archer, c + new NVector2(12f, (k - 2.5f) * 1.4f));
            }
        }
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 4) await Frames(1);
        UnitStore u = _sim.World.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i]) _sim.Enqueue(Command.AttackMove(u.Owner[i], new EntityHandle(i, u.Generation[i]), c + new NVector2(u.Owner[i] == 0 ? 20f : -20f, 0f)));
        int melee = 0;
        for (int t = 0; t < 20 * 30 && melee < 4; t++)
        {
            long now = _sim.TickNumber;
            while (_sim.TickNumber == now) await Frames(1);
            melee = 0;
            for (int i = 0; i < u.Capacity; i++)
                if (u.Alive[i] && u.State[i] == UnitState.Attacking && (u.TypeId[i] == heavy || u.TypeId[i] == raider)) melee++;
        }
        var states = new int[8];
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) states[(int)u.State[i]]++;
        GD.Print($"lines: moving {states[(int)UnitState.Moving]} attacking {states[(int)UnitState.Attacking]} idle {states[(int)UnitState.Idle]}, melee {melee}");
        _camera.SetFocus(c.X, c.Y);
        await Shots(dir, "lines");
    }

    // M7-V5: the Teblor figures (the shipped data, rule 56). With --no-combat (the default for this mode's match), per
    // Teblor model type: player 1 and player 2's figure facing a close camera, idle and held in each of its own clips
    // (closeup-<id>-<clip>.png); then the row (row-40m.png / -20m.png and row-40m-gray.png): every Teblor model type, a
    // Heavy Infantry and a Laborer, player 1's in front and player 2's behind, at the default and the closest zoom. With
    // --teblor-fight the match fights instead: Teblor Warriors and Breakers with Javelin Throwers and Shamans behind
    // (player 1) against Heavy Infantry with Crossbowmen behind (player 2), fight-20m.png / -40m.png once 4 melee units
    // fight, and a close camera on the melee (fight-close.png).
    private async Task TeblorShots(GameData data, string dir)
    {
        int teblor = -1;
        for (int f = 0; f < data.Factions.Length; f++) if (data.Factions[f].Key == "teblor") teblor = f;
        var types = new System.Collections.Generic.List<int>();
        foreach (int t in ModelFileTypes(data)) if (data.Units[t].Faction == teblor) types.Add(t);
        GD.Print($"teblor shots: model types {string.Join(' ', types.ConvertAll(t => data.Units[t].Key))}");
        UnitStore u = _sim.World.Units;
        NVector2 c = Centre();
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--teblor-fight") >= 0)
        {
            await TeblorFight(data, dir, types, c);
            return;
        }
        await CloseUps(data, dir, types, c);
        int heavy = data.FindUnit("malazan_heavy_infantry"), laborer = data.FindUnit("malazan_laborer");
        await Row(data, dir, new System.Collections.Generic.List<int>(types) { heavy, laborer }, "row", c);
    }

    // M7-V5 (shared since M6-V25): per type, player 1 and player 2's figure facing a close camera, idle and held at 40 % of
    // each of its own clips (a worker's three, a type with an ability its cast too): closeup-<id>-<clip>.png.
    private async Task CloseUps(GameData data, string dir, System.Collections.Generic.List<int> types, NVector2 c)
    {
        Camera3D? match = GetViewport().GetCamera3D();
        var close = new Camera3D { Fov = 40f };
        AddChild(close);
        foreach (int type in types)
        {
            ClearUnits();
            Spawn(0, type, c + new NVector2(-1.3f, -3f));
            Spawn(1, type, c + new NVector2(1.3f, -3f));
            await FaceCamera();
            int[] slots = { SlotOf(0, type), SlotOf(1, type) };
            Vector3 mid = (_views.ViewOf(slots[0])!.GlobalPosition + _views.ViewOf(slots[1])!.GlobalPosition) / 2f;
            Vector3 ground = new(mid.X, UnitViews.GroundPoint(_sim.World, slots[0], 1f).Y, mid.Z);
            close.LookAtFromPosition(ground + new Vector3(0f, 2.6f, 8.5f), ground + new Vector3(0f, 1.5f, 0f), Vector3.Up);
            close.MakeCurrent();
            string id = data.Units[type].Key;
            await Frames(10);
            Save(dir, $"closeup-{id}-idle.png");
            foreach (string clip in new[] { "walk", "attack", "gather_gold", "gather_wood", "build", "attack_cast" })
            {
                if (!_views.Models!.HasClip(type, (UnitModels.Clip)Array.IndexOf(UnitModels.ClipNames, (StringName)clip))) continue;
                if (clip.StartsWith("gather", StringComparison.Ordinal) || clip == "build")
                    if (!data.Units[type].IsWorker) continue;
                if (clip == "attack_cast" && data.Units[type].Abilities.Length == 0) continue;
                foreach (int s in slots)
                {
                    AnimationPlayer anim = _views.AnimatorOf(s)!;
                    anim.Active = true;
                    anim.Play(clip, 0);
                    anim.Seek(anim.CurrentAnimationLength * 0.4, true);
                    anim.Active = false; // held: the crowd schedule advances nothing that is inactive
                }
                await Frames(4);
                Save(dir, $"closeup-{id}-{clip}.png");
            }
            foreach (int s in slots) { _views.AnimatorOf(s)!.Active = true; _views.AnimatorOf(s)!.Play("idle"); }
        }
        match?.MakeCurrent();
        close.QueueFree();
    }

    // M7-V5 (shared since M6-V25): the types in a row facing the match camera, player 1's in front and player 2's behind, at
    // the default and the closest zoom (<stem>-40m.png / -20m.png) and a grey copy of the default (<stem>-40m-gray.png).
    private async Task Row(GameData data, string dir, System.Collections.Generic.List<int> row, string stem, NVector2 c)
    {
        ClearUnits();
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < row.Count; k++)
                Spawn(p, row[k], c + new NVector2((k - (row.Count - 1) / 2f) * 2.2f, -4f + p * 3.5f));
        await FaceCamera();
        _camera.MakeCurrent();
        _camera.SetFocus(c.X, c.Y - 1f);
        foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MinZoom })
        {
            _camera.SetZoom(zoom);
            await Frames(10);
            Image img = GetViewport().GetTexture().GetImage();
            img.SavePng(System.IO.Path.Combine(dir, $"{stem}-{zoom:0}m.png"));
            GD.Print($"saved {stem}-{zoom:0}m.png: {string.Join(' ', row.ConvertAll(t => data.Units[t].Key))}, player 1 front, player 2 behind (camera {GetViewport().GetCamera3D()?.Name} at {GetViewport().GetCamera3D()?.GlobalPosition.Y:F1} m)");
            if (zoom != CameraLimits.DefaultZoom) continue;
            for (int y = 0; y < img.GetHeight(); y++)
                for (int x = 0; x < img.GetWidth(); x++)
                {
                    Color px = img.GetPixel(x, y);
                    float l = 0.2126f * px.R + 0.7152f * px.G + 0.0722f * px.B;
                    img.SetPixel(x, y, new Color(l, l, l));
                }
            img.SavePng(System.IO.Path.Combine(dir, $"{stem}-40m-gray.png"));
        }
    }

    // M6-V25: per faction (--figures-faction <id>, else Malazan and Whirlwind), the close-ups of the types --figures-types
    // names (comma-separated ids; else every model type of the faction) and the row of every model type of the faction
    // (figures-<faction>-40m.png / -20m.png / -40m-gray.png), in two players' colours.
    private async Task FigureShots(GameData data, string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        string[] args = OS.GetCmdlineUserArgs();
        string[] factions = Arg(args, "--figures-faction") is string one ? new[] { one } : new[] { "malazan", "whirlwind" };
        string[] picked = (Arg(args, "--figures-types") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        NVector2 c = Centre();
        foreach (string faction in factions)
        {
            var types = new System.Collections.Generic.List<int>();
            foreach (int t in ModelFileTypes(data)) if (data.Factions[data.Units[t].Faction].Key == faction) types.Add(t);
            GD.Print($"figure shots: {faction} model types {string.Join(' ', types.ConvertAll(t => data.Units[t].Key))}");
            var close = types.FindAll(t => picked.Length == 0 || Array.IndexOf(picked, data.Units[t].Key) >= 0);
            await CloseUps(data, dir, close, c);
            await Row(data, dir, types, $"figures-{faction}", c);
        }
    }

    private async Task TeblorFight(GameData data, string dir, System.Collections.Generic.List<int> types, NVector2 c)
    {
        int Find(string id) => data.FindUnit(id);
        int warrior = Find("teblor_warrior"), breaker = Find("teblor_breaker"), javelin = Find("teblor_javelin_thrower"), shaman = Find("teblor_shaman");
        int heavy = Find("malazan_heavy_infantry"), xbow = Find("malazan_crossbowman");
        for (int k = 0; k < 8; k++)
        {
            Spawn(0, k % 4 == 3 ? breaker : warrior, c + new NVector2(-9f, (k - 3.5f) * 1.6f));
            Spawn(1, heavy, c + new NVector2(9f, (k - 3.5f) * 1.3f));
            if (k < 6)
            {
                Spawn(0, k % 3 == 2 ? shaman : javelin, c + new NVector2(-12.5f, (k - 2.5f) * 1.7f));
                Spawn(1, xbow, c + new NVector2(12f, (k - 2.5f) * 1.4f));
            }
        }
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 4) await Frames(1);
        UnitStore u = _sim.World.Units;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i]) _sim.Enqueue(Command.AttackMove(u.Owner[i], new EntityHandle(i, u.Generation[i]), c + new NVector2(u.Owner[i] == 0 ? 20f : -20f, 0f)));
        int melee = 0;
        for (int t = 0; t < 20 * 30 && melee < 4; t++)
        {
            long now = _sim.TickNumber;
            while (_sim.TickNumber == now) await Frames(1);
            melee = 0;
            for (int i = 0; i < u.Capacity; i++)
                if (u.Alive[i] && u.State[i] == UnitState.Attacking && (u.TypeId[i] == heavy || u.TypeId[i] == warrior || u.TypeId[i] == breaker)) melee++;
        }
        var states = new int[8];
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) states[(int)u.State[i]]++;
        GD.Print($"teblor fight: moving {states[(int)UnitState.Moving]} attacking {states[(int)UnitState.Attacking]} idle {states[(int)UnitState.Idle]}, melee {melee}");
        _camera.SetFocus(c.X - 2f, c.Y);
        await Shots(dir, "fight");
        Camera3D? match = GetViewport().GetCamera3D();
        var close = new Camera3D { Fov = 45f };
        AddChild(close);
        Vector3 focus = Vector3.Zero;
        int n = 0;
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i] && u.State[i] == UnitState.Attacking && _views.ViewOf(i) is MeshInstance3D v && (u.TypeId[i] == warrior || u.TypeId[i] == breaker)) { focus += v.GlobalPosition; n++; }
        if (n > 0)
        {
            focus /= n;
            close.LookAtFromPosition(focus + new Vector3(0f, 6f, 13f), focus, Vector3.Up);
            close.MakeCurrent();
            await Frames(6);
            Save(dir, "fight-close.png");
        }
        match?.MakeCurrent();
        close.QueueFree();
    }

    // M6-V24: before / after pictures of every model type for the merged-surface import, taken the same way on the base and
    // on the branch so they can be laid side by side or diffed: per type, player 1's and player 2's figure facing the
    // camera, both held at idle's first frame (no clip time in the picture), from a close camera in front and behind
    // (cmp-<id>-front.png / -back.png) and from the match camera at the nearest, default and farthest zoom (-20m / -40m /
    // -60m.png: the far ones read the textures' small mip levels).
    private async Task CompareShots(GameData data, string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        Camera3D? match = GetViewport().GetCamera3D();
        var close = new Camera3D { Fov = 40f };
        AddChild(close);
        NVector2 c = Centre();
        string? only = Arg(OS.GetCmdlineUserArgs(), "--compare-only"); // one type id, for a quick look
        foreach (int type in ModelFileTypes(data))
        {
            if (only != null && data.Units[type].Key != only) continue;
            ClearUnits();
            Spawn(0, type, c + new NVector2(-1.3f, -3f));
            Spawn(1, type, c + new NVector2(1.3f, -3f));
            await FaceCamera();
            int[] slots = { SlotOf(0, type), SlotOf(1, type) };
            if (slots[0] < 0 || slots[1] < 0 || _views.AnimatorOf(slots[0]) == null) continue;
            foreach (int s in slots)
            {
                AnimationPlayer anim = _views.AnimatorOf(s)!;
                anim.Active = true;
                anim.Play("idle", 0);
                anim.Seek(0.0, true);
                anim.Active = false; // held: the crowd schedule advances nothing that is inactive
            }
            string id = data.Units[type].Key;
            float k = Math.Max(1f, data.Units[type].Scale);
            Vector3 mid = (_views.ViewOf(slots[0])!.GlobalPosition + _views.ViewOf(slots[1])!.GlobalPosition) / 2f;
            Vector3 ground = new(mid.X, UnitViews.GroundPoint(_sim.World, slots[0], 1f).Y, mid.Z);
            foreach ((string side, float z) in new[] { ("front", 1f), ("back", -1f) })
            {
                close.LookAtFromPosition(ground + new Vector3(0f, 2.2f * k, 6.5f * k * z), ground + new Vector3(0f, 1.0f * k, 0f), Vector3.Up);
                close.MakeCurrent();
                await Frames(6);
                Save(dir, $"cmp-{id}-{side}.png");
            }
            match?.MakeCurrent();
            _camera.SetFocus(mid.X, mid.Z);
            foreach (float zoom in new[] { CameraLimits.MinZoom, CameraLimits.DefaultZoom, CameraLimits.MaxZoom })
            {
                _camera.SetZoom(zoom);
                await Frames(6);
                Save(dir, $"cmp-{id}-{zoom:0}m.png");
            }
        }
        match?.MakeCurrent();
        close.QueueFree();
    }

    private void ClearUnits()
    {
        UnitStore u = _sim.World.Units;
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i]) u.Free(new EntityHandle(i, u.Generation[i]));
    }

    // Everyone walks 3 m toward the camera (+y is down the screen), so each ends facing it, then stands.
    private async Task FaceCamera()
    {
        UnitStore u = _sim.World.Units;
        long at = _sim.TickNumber;
        while (_sim.TickNumber < at + 4) await Frames(1);
        for (int i = 0; i < u.Capacity; i++)
            if (u.Alive[i]) _sim.Enqueue(Command.Move(u.Owner[i], new EntityHandle(i, u.Generation[i]), u.Position[i] + new NVector2(0f, 3f)));
        at = _sim.TickNumber;
        while (_sim.TickNumber < at + 50) await Frames(1);
    }

    private int SlotOf(int owner, int type)
    {
        UnitStore u = _sim.World.Units;
        for (int i = 0; i < u.Capacity; i++) if (u.Alive[i] && u.Owner[i] == owner && u.TypeId[i] == type) return i;
        return -1;
    }

    private void Save(string dir, string name)
    {
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, name));
        GD.Print($"saved {name}");
    }

    // One picture at 20 m and one at 40 m; the sim keeps running between them (the figures move on).
    private async Task Shots(string dir, string stem)
    {
        foreach (float zoom in new[] { CameraLimits.MinZoom, CameraLimits.DefaultZoom })
        {
            _camera.SetZoom(zoom);
            await Frames(8);
            Image img = GetViewport().GetTexture().GetImage();
            string name = $"{stem}-{zoom:0}m.png";
            img.SavePng(System.IO.Path.Combine(dir, name));
            GD.Print($"saved {name}; crowd animation: {_views.Crowd.AdvancedLastFrame} of {_views.Crowd.EligibleLastFrame} shown players advanced in the last frame");
        }
    }

    // M6-V26: `count` finished buildings of the types that have a model file, in turn, owned by players 0 and 1 in turn, packed
    // edge to edge (60 with a free cell round each don't fit on screen beside 400 figures), one at a time (a spawn that would
    // seal ground off is refused: the next anchor is tried), on the open anchors nearest `c` (nearest first, ties by cell index) whose footprint's
    // four corners the bench camera shows, then (if those run out) the nearest others; the crowds' two blocks (and 2 m round
    // them) kept free.
    private void PlaceBenchBuildings(GameData data, NVector2 c, int count, int perSide)
    {
        World w = _sim.World;
        var types = new System.Collections.Generic.List<int>();
        for (int t = 0; t < data.Buildings.Length; t++) if (ResourceLoader.Exists(BuildingModels.PathFor(data, data.Buildings[t]))) types.Add(t);
        // M6-V30: --bench-building-types <id,id> keeps only those of them (one type's cost against its box).
        if (Arg(OS.GetCmdlineUserArgs(), "--bench-building-types") is string only)
            types = types.FindAll(t => Array.IndexOf(only.Split(','), data.Buildings[t].Key) >= 0);
        if (types.Count == 0) { GD.Print("bench: no building type has a model file"); return; }
        const float cs = Rts.Sim.Map.MapConstants.CellSize;
        int gw = w.NavGrid.Width, gh = w.NavGrid.Height;
        var taken = new bool[gw * gh];
        // The crowds' blocks (Bench's layout: 14 m to 14 + columns x 1.3 m either side of c, 20 rows of 1.3 m).
        float reach = 14f + (perSide / 20 + 1) * 1.3f + 2f;
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                float dx = Math.Abs((x + 0.5f) * cs - c.X), dz = Math.Abs((y + 0.5f) * cs - c.Y);
                if (dx >= 12f && dx <= reach && dz <= 16f) taken[y * gw + x] = true;
            }
        var anchors = new System.Collections.Generic.List<int>();
        for (int y = 1; y < gh - 1; y++)
            for (int x = 1; x < gw - 1; x++)
                if (Math.Abs((x + 0.5f) * cs - c.X) < 70f && Math.Abs((y + 0.5f) * cs - c.Y) < 50f) anchors.Add(y * gw + x);
        anchors.Sort((a, b) =>
        {
            float da = NVector2.DistanceSquared(new NVector2((a % gw + 2f) * cs, (a / gw + 2f) * cs), c);
            float db = NVector2.DistanceSquared(new NVector2((b % gw + 2f) * cs, (b / gw + 2f) * cs), c);
            return da != db ? da.CompareTo(db) : a.CompareTo(b);
        });
        int placed = 0;
        Rect2 screen = GetViewport().GetVisibleRect().Grow(-8f);
        for (int pass = 0; pass < 2; pass++)
            foreach (int anchor in anchors)
            {
                if (placed >= count) break;
                int type = types[placed % types.Count];
                BuildingDef def = data.Buildings[type];
                int cx = anchor % gw, cy = anchor / gw;
                if (!FreeFootprint(w, taken, def, cx, cy) || !w.Buildings.Fits(type, anchor)) continue;
                if (pass == 0)
                {
                    bool seen = true;
                    for (int k = 0; k < 4 && seen; k++)
                    {
                        float x = (cx + (k % 2) * def.FootprintWidth) * cs, z = (cy + (k / 2) * def.FootprintHeight) * cs;
                        var at = new Vector3(x, TerrainHeight.At(w.Heightmap, x, z), z);
                        seen = !_camera.IsPositionBehind(at) && screen.HasPoint(_camera.UnprojectPosition(at));
                    }
                    if (!seen) continue;
                }
                _sim.Enqueue(Command.SpawnBuilding(placed % 2, type, Rts.Sim.ViewApi.PlacementGhost.AnchorPoint(w.NavGrid, anchor)));
                _sim.Tick();
                _sim.Tick(); // a command applies at the start of the tick after the one it was queued for
                int slot = w.Buildings.SlotAt(cx, cy);
                if (slot < 0 || w.Buildings.Cell[slot] != anchor) continue;
                for (int yy = cy; yy < cy + def.FootprintHeight; yy++)
                    for (int xx = cx; xx < cx + def.FootprintWidth; xx++)
                        taken[yy * gw + xx] = true;
                placed++;
            }
        GD.Print($"bench: {placed} buildings placed ({string.Join(' ', types.ConvertAll(t => data.Buildings[t].Key))} in turn), drawn as {(BuildingViews.UseModels ? "models" : "boxes (--building-boxes)")}");
    }

    private static bool FreeFootprint(World w, bool[] taken, BuildingDef def, int cx, int cy)
    {
        for (int y = cy; y < cy + def.FootprintHeight; y++)
            for (int x = cx; x < cx + def.FootprintWidth; x++)
            {
                if (x < 0 || y < 0 || x >= w.NavGrid.Width || y >= w.NavGrid.Height) return false;
                if (taken[y * w.NavGrid.Width + x] || !w.NavGrid.IsPassable(x, y)) return false;
            }
        return true;
    }

    // How many live buildings, and how many of them have their footprint's centre on screen, and how many are drawn as models.
    private void PrintBenchBuildings(GameData data)
    {
        World w = _sim.World;
        var views = _match.GetNode<BuildingViews>("World3D/BuildingViews");
        Rect2 screen = GetViewport().GetVisibleRect();
        int live = 0, onScreen = 0, models = 0;
        for (int i = 0; i < w.Buildings.Capacity; i++)
        {
            if (!w.Buildings.Alive[i]) continue;
            live++;
            if (views.ShownAsModel(i)) models++;
            NVector2 p = StartBase.FootprintCenter(w.NavGrid, data.Buildings[w.Buildings.TypeId[i]], w.Buildings.Cell[i]);
            var at = new Vector3(p.X, TerrainHeight.At(w.Heightmap, p.X, p.Y), p.Y);
            if (!_camera.IsPositionBehind(at) && screen.HasPoint(_camera.UnprojectPosition(at))) onScreen++;
        }
        GD.Print($"bench: {live} buildings, {onScreen} with their centre on screen, {models} drawn as models");
    }

    private static int Nodes(Node n)
    {
        int count = 1;
        foreach (Node child in n.GetChildren()) count += Nodes(child);
        return count;
    }

    // The open, level ground nearest the map's centre: a 24 x 16 cell box (48 x 32 m) of one level, no ramp, all passable.
    private NVector2 Centre()
    {
        World w = _sim.World;
        Rts.Sim.Map.Heightmap h = w.Heightmap;
        const int bw = 24, bh = 16;
        int best = int.MaxValue;
        NVector2 found = new NVector2(h.Width, h.Height) * (Rts.Sim.Map.MapConstants.CellSize / 2f);
        for (int y0 = 0; y0 + bh < h.Height; y0 += 2)
            for (int x0 = 0; x0 + bw < h.Width; x0 += 2)
            {
                int level = h.LevelAt(x0, y0);
                bool ok = true;
                for (int y = y0; y < y0 + bh && ok; y++)
                    for (int x = x0; x < x0 + bw && ok; x++)
                        ok = h.LevelAt(x, y) == level && !h.IsRamp(x, y) && w.NavGrid.IsPassable(x, y);
                int d = Math.Abs(x0 + bw / 2 - h.Width / 2) + Math.Abs(y0 + bh / 2 - h.Height / 2);
                if (!ok || d >= best) continue;
                best = d;
                found = new NVector2(x0 + bw / 2f, y0 + bh / 2f) * Rts.Sim.Map.MapConstants.CellSize;
            }
        return found;
    }

    private void Spawn(int player, int type, NVector2 at) => _sim.Enqueue(Command.SpawnUnit(player, type, at));

    private static string? Arg(string[] args, string flag)
    {
        int i = Array.IndexOf(args, flag);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
