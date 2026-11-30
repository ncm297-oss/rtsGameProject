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
using Rts.Sim.Replays;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V36 criteria 5 to 9: the Battering Ram's log (the rigid model type whose file has a hang; no unit id literal) swung by the
/// view on its ropes from the sim's windup and cooldown counters, through the real runner and views.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/RamLogTest.tscn</c>; prints "RAM LOG TEST
/// PASS" or FAIL lines. The log's pose is checked against its function, <see cref="UnitModels.Parts.HangPose"/> of
/// <see cref="UnitViews.SwingShare"/> (0 for a swing the view noted as given up). Rows:
/// <list type="bullet">
/// <item>(A) three hits on an enemy building at game speed 1, 60 frames a second: the drawn pose (log and ropes) equals the function
/// on every frame; the log at its foremost (share 1, within 0.001) within one tick of each hit and nowhere else; at rest on the
/// last frame before each next windup; level (its turn from rest at most 1 degree) on every frame; its centre moving at most
/// 0.15 m between two frames while it swings (rule 88).</item>
/// <item>(L) a save at every tick of a hit's cycle, loaded into a fresh view: the same log pose as live.</item>
/// <item>(R) the recording of (A) played back: the same log pose at every tick as live.</item>
/// <item>(S) a seeded random run (frame times 4 to 40 ms, game speed 1, 2 or 4 changed every 50 frames, 2,000 frames): the drawn
/// pose equals the function on every frame.</item>
/// <item>(6) at rest: never attacked (300 frames), driving 20 m, and dead (the wreck draws the body with the log and ropes at rest).</item>
/// <item>(8) a swing given up before its hit: the Ram ordered away mid-windup; its target razed by another Ram during its windup.
/// The log back at rest from the next tick and no forward swing completed.</item>
/// <item>(F) a forged copy of the data (the Ram's windup 0.6 s, cooldown 1.5 s, written into a scratch copy of the data folder):
/// the windup and the hits follow the copy's timing, the log foremost at each hit and at rest before each windup.</item>
/// <item>(9) the log against the body, in the model's frame at five poses from rest to foremost: no edge of either crosses a face
/// of the other (it passes through no post, beam or roof); on every ramp's middle at four facings and at 2,000 seeded random
/// placements, the log's pose relative to the tilted model is its pose on flat ground; 70 Ram deaths in one tick: 64 wrecks
/// and 6 discs.</item>
/// <item>(M) 40 Rams battering: 360 frames of the three views allocate 0 bytes.</item>
/// </list>
/// </remarks>
public partial class RamLogTest : MachineSceneBase
{
    private const string Tag = "RAM LOG TEST";
    private const double FrameSeconds = 1.0 / 60.0;
    private int _ram = -1;
    private UnitModels.Parts _parts = null!;
    private AttackDef _attack = null!;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            var probe = new UnitModels(Data, new uint[] { 0xC03030 });
            foreach (int t in Rigid) if (_ram < 0 && probe.PartsOf(t)?.Hang != null) _ram = t;
            if (Check(_ram >= 0, "no rigidModels type has a hang"))
            {
                _attack = Data.Units[_ram].Attack;
                StartMatch(fog: false, record: true, drive: true);
                _parts = Units.Models!.PartsOf(_ram)!;
                // A unit of the second player's far from every row, held, so the rows' razed buildings never defeat that player
                // (a player who built and has no unit and no producing building is defeated, and its spawns are refused).
                int keeper = Spawn(1, _ram, FarSpot(90f, 8));
                Sim.Enqueue(Command.HoldPosition(1, Handle(keeper)));
                GD.Print(string.Create(CultureInfo.InvariantCulture,
                    $"{Data.Units[_ram].Key}: ropes {_parts.HangLength:F2} m turning {Mathf.RadToDeg(_parts.HangRadians):F1} deg (the log moves {_parts.HangOffset(1f).Length():F3} m); windup {_attack.WindupTicks} ticks, cooldown {_attack.CooldownTicks} ticks, back at rest after {UnitViews.SwingReturnTicks(_attack.WindupTicks, _attack.CooldownTicks):F0} ticks"));
                var live = new Dictionary<int, (int Slot, Vector3 Log)>();
                int lastLive = await CycleRow(live);
                Replay replay = Runner.Recorder!.ToReplay();
                await ReplayRow(replay, live, lastLive);
                await LoadRows();
                RandomRow();
                AllocationRow();
                RestRows();
                GivenUpRows();
                GeometryRow();
                RampRows();
                WreckPoolRow();
                await EndMatch();
                await ForgedRow();
            }
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"{Tag}: ran {watch.Elapsed.TotalSeconds:F1} s"));
        Finish(Tag);
    }

    // ---- driving and the function ----

    private void Frame(double dt)
    {
        Runner.FixedFrameDelta = dt;
        Runner._Process(dt);
        Units._Process(dt);
        Combat._Process(dt);
        Shots._Process(dt);
    }

    /// <summary>The share the log of slot <paramref name="slot"/> should be drawn at: the sim's swing, 0 for one the view noted as given up.</summary>
    private float Want(int slot, float alpha)
    {
        float share = UnitViews.SwingShare(W, slot, alpha, out _);
        return Units.NoteOf(W, slot) == UnitViews.SwingNote.GivenUp ? 0f : share;
    }

    // Whether slot `slot`'s log and ropes are drawn at the function's pose for `alpha`.
    private bool AtFunction(int slot, float alpha, out float share)
    {
        share = Want(slot, alpha);
        Node3D? log = Units.HangNodeOf(slot), ropes = Units.RopesNodeOf(slot);
        return log != null && log.Transform.IsEqualApprox(_parts.HangPose(share)) && (ropes == null || ropes.Transform.IsEqualApprox(_parts.RopesPose(share)));
    }

    // The log's turn from its rest basis, degrees (it must stay level: a hang never turns).
    private float Turn(int slot)
    {
        Node3D log = Units.HangNodeOf(slot)!;
        Basis rel = _parts.HangRest.Basis.Inverse() * log.Transform.Basis;
        float c = Math.Clamp((rel.X.X + rel.Y.Y + rel.Z.Z - 1f) / 2f, -1f, 1f);
        return Mathf.RadToDeg(MathF.Acos(c));
    }

    // The log's offset from rest in the model's frame (scale 1: the Ram's data scale), as drawn.
    private Vector3 Offset(int slot) => Units.HangNodeOf(slot)!.Transform.Origin - _parts.HangRest.Origin;

    // An enemy building centred on `centre`: of player `player`'s faction's types, the one with the most (or least) hit points
    // that the sim lets spawn there (a type refused, such as a second of a kind a player may hold one of, gives way to the next).
    private int SpawnTargetBuilding(int player, NVector2 centre, bool most = true)
    {
        int faction = W.Config.Seats[player].Faction;
        var types = new List<int>();
        for (int b = 0; b < Data.Buildings.Length; b++) if (Data.Buildings[b].Faction == faction && Data.Buildings[b].Hp > 0) types.Add(b);
        types.Sort((x, y) => most ? Data.Buildings[y].Hp.CompareTo(Data.Buildings[x].Hp) : Data.Buildings[x].Hp.CompareTo(Data.Buildings[y].Hp));
        foreach (int type in types)
        {
            BuildingDef def = Data.Buildings[type];
            var anchor = centre - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
            var before = new bool[W.Buildings.Capacity];
            for (int i = 0; i < before.Length; i++) before[i] = W.Buildings.Alive[i];
            Sim.Enqueue(Command.SpawnBuilding(player, type, anchor));
            Tick();
            Tick();
            for (int i = 0; i < W.Buildings.Capacity; i++)
                if (W.Buildings.Alive[i] && !before[i]) return i;
            W.NavGrid.WorldToCell(anchor, out int ax, out int ay);
            GD.Print($"(building) {def.Key} refused at ({anchor.X:F1}, {anchor.Y:F1}): fits {W.Buildings.Fits(type, ay * W.NavGrid.Width + ax)}, buildings alive {W.Buildings.Count}");
        }
        return -1;
    }

    private EntityHandle BuildingHandle(int slot) => new(slot, W.Buildings.Generation[slot]);

    // Half the building's footprint along x, m.
    private float HalfWidth(int b) => Data.Buildings[W.Buildings.TypeId[b]].FootprintWidth * Rts.Sim.Map.MapConstants.CellSize / 2f;

    // A flat spot at least `far` m from every live building and unit.
    private NVector2 FarSpot(float far, int reach)
    {
        for (int skip = 0; skip < 4000; skip += 7)
        {
            NVector2 p = FlatSpot(skip, reach);
            bool ok = true;
            for (int i = 0; i < W.Buildings.Capacity && ok; i++)
                if (W.Buildings.Alive[i]) ok = NVector2.Distance(W.NavGrid.CellCenter(W.Buildings.Cell[i] % W.NavGrid.Width, W.Buildings.Cell[i] / W.NavGrid.Width), p) > far;
            for (int i = 0; i < U.Capacity && ok; i++)
                if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
            if (ok) return p;
        }
        return FlatSpot(0, reach);
    }

    // ---- (A) ----

    private record struct FrameRow(int Tick, int Windup, float Share, Vector3 Offset, bool AtFunction, float Turn);

    private async Task<int> CycleRow(Dictionary<int, (int Slot, Vector3 Log)> live)
    {
        NVector2 spot = FarSpot(40f, 10);
        int b = SpawnTargetBuilding(1, spot);
        if (!Check(b >= 0, "(A) no target building")) return W.TickNumber;
        int r = Spawn(0, _ram, spot + new NVector2(HalfWidth(b) + 3f, 0f));
        Sim.Enqueue(Command.Attack(0, Handle(r), BuildingHandle(b), true));
        var rows = new List<FrameRow>();
        var hits = new List<int>();
        int hp = W.Buildings.Hp[b], lastTick = W.TickNumber, end = -1;
        for (int f = 0; f < 60 * 60 && (end < 0 || W.TickNumber < end); f++)
        {
            Frame(FrameSeconds);
            if (W.TickNumber != lastTick)
            {
                if (W.Buildings.Hp[b] < hp)
                {
                    hits.Add(W.TickNumber);
                    if (hits.Count == 3) end = W.TickNumber + _attack.CooldownTicks - _attack.WindupTicks - 2;
                }
                hp = W.Buildings.Hp[b];
                // (R) and (L): the pose at this tick, alpha 0.5, then the frame's own drawing again.
                Units.Sync(W, 0.5f, 0f);
                live[W.TickNumber] = (r, Units.HangNodeOf(r)!.Transform.Origin);
                Units.Sync(W, (float)Runner.Alpha, 0f);
                lastTick = W.TickNumber;
            }
            bool at = AtFunction(r, (float)Runner.Alpha, out float share);
            rows.Add(new FrameRow(W.TickNumber, U.WindupTicks[r], Units.ShownSwing(r), Offset(r), at, Turn(r)));
        }
        int offFunction = 0, foremostAway = 0, restBefore = 0, windupsAfterFirst = 0;
        float worstTurn = 0f, worstStep = 0f, worstForemost = 1f;
        var foremostAt = new List<int>();
        for (int k = 0; k < rows.Count; k++)
        {
            FrameRow row = rows[k];
            if (!row.AtFunction) offFunction++;
            worstTurn = Math.Max(worstTurn, row.Turn);
            if (k > 0 && (row.Share != 0f || rows[k - 1].Share != 0f)) worstStep = Math.Max(worstStep, (row.Offset - rows[k - 1].Offset).Length());
            if (row.Share >= 0.999f)
            {
                bool nearHit = hits.Exists(h => Math.Abs(row.Tick - h) <= 1);
                if (!nearHit) foremostAway++;
                else if (!foremostAt.Contains(row.Tick)) foremostAt.Add(row.Tick);
            }
            // The last frame before each windup after the first: at rest.
            if (k + 1 < rows.Count && rows[k + 1].Windup == _attack.WindupTicks && row.Windup != _attack.WindupTicks && hits.Count > 0 && row.Tick > hits[0])
            {
                windupsAfterFirst++;
                if (row.Share != 0f || row.Offset != Vector3.Zero) restBefore++;
            }
        }
        // Per hit: the most forward share drawn within one tick of it.
        foreach (int h in hits)
        {
            float most = 0f;
            foreach (FrameRow row in rows) if (Math.Abs(row.Tick - h) <= 1) most = Math.Max(most, row.Share);
            worstForemost = Math.Min(worstForemost, most);
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(A) x1 60 fps: {rows.Count} frames, hits at ticks {string.Join(", ", hits)}; frames off the function {offFunction}; the log within one tick of each hit at least at share {worstForemost:F4} (foremost frames away from a hit {foremostAway}); {windupsAfterFirst} windups after the first, {restBefore} with the log away from rest on the frame before; turned at most {worstTurn:F4} deg; its centre moved at most {worstStep:F4} m between two frames"));
        Check(hits.Count == 3 && offFunction == 0, $"(A) {hits.Count} hits, {offFunction} frames off the function");
        Check(worstForemost >= 0.999f && foremostAway == 0, $"(A) foremost {worstForemost} near the hits, {foremostAway} foremost frames away from them");
        Check(windupsAfterFirst >= 2 && restBefore == 0, $"(A) {windupsAfterFirst} windups, {restBefore} not at rest before");
        Check(worstTurn <= 1f, $"(A) the log turned {worstTurn} deg");
        Check(worstStep <= 0.15f && worstStep > 0f, $"(A) the log's centre moved {worstStep} m between two frames");
        _cycleRam = r;
        _cycleBuilding = b;
        await Frames(1);
        return W.TickNumber;
    }

    private int _cycleRam = -1, _cycleBuilding = -1;

    // ---- (R) ----

    private async Task ReplayRow(Replay replay, Dictionary<int, (int Slot, Vector3 Log)> live, int lastLive)
    {
        var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(other);
        ReplayError refused = other.StartReplay(Data, replay, LaunchOptions.Parse(new[] { "--mute", "--no-fog" }), "ram-log-test.rts-replay");
        if (!Check(refused == ReplayError.None, $"(R) the recording refused: {refused}")) { other.QueueFree(); return; }
        var runner = other.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        runner.FixedFrameDelta = 0.05;
        var views = other.GetNode<UnitViews>("World3D/UnitViews");
        World pw = runner.Simulation!.World;
        int compared = 0, differ = 0, swinging = 0;
        string first = "";
        while (runner.PlaybackState == PlaybackState.Playing && pw.TickNumber < lastLive)
        {
            int before = pw.TickNumber;
            runner._Process(0.05);
            if (pw.TickNumber == before || !live.TryGetValue(pw.TickNumber, out var want)) continue;
            views.Sync(pw, 0.5f, 0f);
            Vector3 got = views.HangNodeOf(want.Slot)?.Transform.Origin ?? new Vector3(float.NaN, 0f, 0f);
            compared++;
            if (want.Log != _parts.HangRest.Origin) swinging++;
            if (got != want.Log)
            {
                differ++;
                if (first.Length == 0) first = $"tick {pw.TickNumber}: live {want.Log}, replay {got}";
            }
        }
        GD.Print($"(R) the recording of (A) played back: {compared} ticks compared ({swinging} with the log away from rest), {differ} differ {first}; playback {runner.PlaybackState} ({runner.PlaybackError}) at tick {pw.TickNumber}");
        Check(compared >= live.Count - 2 && swinging > 10 && differ == 0, $"(R) {compared} of {live.Count} compared, {swinging} swinging, {differ} differ: {first}");
        RemoveChild(other);
        other.QueueFree();
        await Frames(1);
    }

    // ---- (L) ----

    private Simulation? SaveLoad()
    {
        using var stream = new MemoryStream();
        if (!Sim.TrySave(stream, out _)) return null;
        stream.Position = 0;
        return Simulation.TryLoad(Data, stream, out Simulation? loaded, out _) ? loaded : null;
    }

    private async Task LoadRows()
    {
        int r = _cycleRam, saves = 0, swinging = 0;
        float worst = 0f;
        string worstAt = "";
        int start = -1;
        for (int f = 0; f < 60 * 30 && (start < 0 || W.TickNumber < start + _attack.CooldownTicks); f++)
        {
            int before = W.TickNumber;
            Frame(FrameSeconds);
            if (W.TickNumber == before) continue;
            if (start < 0 && U.WindupTicks[r] == _attack.WindupTicks) start = W.TickNumber;
            if (start < 0) continue;
            Units.Sync(W, 0.5f, 0f);
            Vector3 live = Units.HangNodeOf(r)!.Transform.Origin;
            Simulation? loaded = SaveLoad();
            if (!Check(loaded != null, $"(L) tick {W.TickNumber}: save / load failed")) break;
            var fresh = new UnitViews();
            AddChild(fresh);
            fresh.Bind(Data, loaded!.World.Units.Capacity, MatchNode.PlayerRgb);
            fresh.Sync(loaded.World, 0.5f, 0f);
            Vector3 got = fresh.HangNodeOf(r)?.Transform.Origin ?? new Vector3(float.NaN, 0f, 0f);
            float d = got.IsFinite() ? (got - live).Length() : float.PositiveInfinity;
            if (d > worst) { worst = d; worstAt = $"tick {W.TickNumber} (live {live}, loaded {got})"; }
            if (live != _parts.HangRest.Origin) swinging++;
            saves++;
            RemoveChild(fresh);
            fresh.QueueFree();
            Units.Sync(W, (float)Runner.Alpha, 0f);
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(L) {saves} saves over one hit's cycle ({swinging} with the log away from rest), each loaded into a fresh view: the log at most {worst:F5} m from the live one {worstAt}"));
        Check(saves >= _attack.CooldownTicks && swinging > 10 && worst <= 1e-5f, $"(L) {saves} saves, {swinging} swinging, worst {worst} at {worstAt}");
        await Frames(1);
    }

    // ---- (S) ----

    private void RandomRow()
    {
        int r = _cycleRam, b = _cycleBuilding;
        var rng = new Random(3604);
        double[] speeds = { 1.0, 2.0, 4.0 };
        int frames = 0, off = 0, hits = 0, rebuilt = 0, swinging = 0;
        int hp = W.Buildings.IsAlive(BuildingHandle(b)) ? W.Buildings.Hp[b] : 0;
        string first = "";
        for (int f = 0; f < 2000; f++)
        {
            if (f % 50 == 0) Runner.GameSpeed = speeds[rng.Next(speeds.Length)];
            if (!W.Buildings.Alive[b])
            {
                // The building fell: a new one beside the Ram, and the attack ordered again (the row is about the log, not the siege).
                int nb = SpawnTargetBuilding(1, FarSpot(25f, 10));
                if (nb >= 0) { b = nb; rebuilt++; Sim.Enqueue(Command.Attack(0, Handle(r), BuildingHandle(b), true)); }
                hp = W.Buildings.Alive[b] ? W.Buildings.Hp[b] : 0;
            }
            Frame((4 + rng.Next(37)) / 1000.0);
            frames++;
            if (W.Buildings.Alive[b] && W.Buildings.Hp[b] < hp) hits++;
            if (W.Buildings.Alive[b]) hp = W.Buildings.Hp[b];
            if (Units.ShownSwing(r) > 0f) swinging++;
            if (!AtFunction(r, (float)Runner.Alpha, out float share))
            {
                off++;
                if (first.Length == 0) first = string.Create(CultureInfo.InvariantCulture, $" (first: frame {f}, tick {W.TickNumber}, want share {share:F4}, drawn {Units.ShownSwing(r):F4})");
            }
        }
        Runner.GameSpeed = 1.0;
        GD.Print($"(S) seeded random frames (4-40 ms, speeds 1 / 2 / 4): {frames} frames, {hits} hits, {swinging} frames with the log away from rest, {rebuilt} buildings put up again; frames off the function {off}{first}");
        Check(frames == 2000 && hits >= 5 && swinging > 100 && off == 0, $"(S) {frames} frames, {hits} hits, {swinging} swinging, {off} off{first}");
        _cycleBuilding = b;
    }

    // ---- (6) ----

    private void RestRows()
    {
        NVector2 spot = FarSpot(45f, 12);
        int idle = Spawn(0, _ram, spot);
        float worst = 0f;
        for (int f = 0; f < 300; f++) { Frame(FrameSeconds); worst = Math.Max(worst, Offset(idle).Length()); }
        Sim.Enqueue(Command.Move(0, Handle(idle), spot + new NVector2(20f, 0f)));
        float moving = 0f;
        int movingFrames = 0;
        for (int f = 0; f < 60 * 15; f++)
        {
            Frame(FrameSeconds);
            if (U.State[idle] == UnitState.Moving) { movingFrames++; moving = Math.Max(moving, Offset(idle).Length()); }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(6) never attacked: the log at most {worst:F5} m from rest over 300 frames; driving 20 m ({movingFrames} frames moving): at most {moving:F5} m"));
        Check(worst == 0f && movingFrames > 60 && moving == 0f, $"(6) idle {worst}, moving {moving} over {movingFrames} frames");
        Free(idle);

        // Dead: the wreck draws the body with the log and ropes at rest, so its mesh holds every vertex of the model at rest.
        UnitModels models = Units.Models!;
        Mesh? wreck = models.BodyMesh(_ram);
        MultiMesh? pool = Combat.WreckMesh(_ram);
        Aabb rest = models.MeshBounds(_ram);
        Aabb drawn = wreck == null ? default : models.BodyToRoot(_ram) * wreck.GetAabb();
        int wreckVerts = 0;
        for (int s = 0; wreck != null && s < wreck.GetSurfaceCount(); s++) wreckVerts += wreck.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
        int modelVerts = 0;
        Node3D inst = models.Instantiate(_ram, out MeshInstance3D body);
        foreach (Node n in inst.FindChildren("*", "MeshInstance3D", true, false))
            for (int s = 0; s < ((MeshInstance3D)n).Mesh.GetSurfaceCount(); s++) modelVerts += ((MeshInstance3D)n).Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
        inst.Free();
        float boundsOff = (drawn.Position - rest.Position).Length() + (drawn.End - rest.End).Length();
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(6) dead: the wreck's mesh is the body with the log and ropes at rest: {wreckVerts} vertices (the model's meshes {modelVerts}); its bounds {boundsOff:F5} m from the model's at rest; the wreck pool draws it {pool?.Mesh == wreck}"));
        Check(wreck != null && wreckVerts == modelVerts && boundsOff <= 1e-3f && pool?.Mesh == wreck, $"(6) dead: {wreckVerts} vs {modelVerts} vertices, bounds {boundsOff}, pool {pool?.Mesh == wreck}");
    }

    // ---- (8) ----

    private void GivenUpRows()
    {
        // Ordered away mid-windup.
        {
            NVector2 spot = FarSpot(45f, 10);
            int b = SpawnTargetBuilding(1, spot);
            if (!Check(b >= 0, "(8) no building")) return;
            int r = Spawn(0, _ram, spot + new NVector2(HalfWidth(b) + 3f, 0f));
            Sim.Enqueue(Command.Attack(0, Handle(r), BuildingHandle(b), true));
            int given = -1, again = -1;
            float after = 0f, mostBefore = 0f;
            for (int f = 0; f < 60 * 20 && again < 0; f++)
            {
                Frame(FrameSeconds);
                if (given < 0 && U.WindupTicks[r] == _attack.WindupTicks / 2)
                {
                    given = W.TickNumber;
                    mostBefore = Units.ShownSwing(r);
                    Sim.Enqueue(Command.Move(0, Handle(r), U.Position[r] + new NVector2(12f, 0f)));
                }
                if (given >= 0 && W.TickNumber > given + 1) after = Math.Max(after, Offset(r).Length());
                if (given >= 0 && W.TickNumber > given + 60 * 4) again = W.TickNumber;
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(8) ordered away mid-windup (tick {given}, the log at share {mostBefore:F3}): from the next tick on the log at most {after:F5} m from rest"));
            Check(given >= 0 && mostBefore > 0f && mostBefore < 1f && after == 0f, $"(8) ordered away: given {given}, share {mostBefore}, after {after}");
            Free(r);
        }
        // Its target razed by another Ram during its windup: a second Ram wears the building down to one hit, then this one's
        // attack is ordered so its windup spans the second's killing hit.
        {
            NVector2 spot = FarSpot(45f, 10);
            int b = SpawnTargetBuilding(1, spot);
            if (!Check(b >= 0, "(8) no building to raze")) return;
            float half = HalfWidth(b);
            int killer = Spawn(0, _ram, spot + new NVector2(half + 2f, 0f));
            // Held just out of its reach (0.8 m from the wall, its range 0.5), so it never takes the building up by itself.
            float west = W.Buildings.Cell[b] % W.NavGrid.Width * Rts.Sim.Map.MapConstants.CellSize;
            int ram = Spawn(0, _ram, new NVector2(west - U.Radius[killer] - _attack.Range - 0.3f, spot.Y));
            Sim.Enqueue(Command.HoldPosition(0, Handle(ram)));
            Sim.Enqueue(Command.Attack(0, Handle(killer), BuildingHandle(b), true));
            EntityHandle bh = BuildingHandle(b);
            int hp = W.Buildings.Hp[b], hit = -1, lastHit = -1, ordered = -1, razed = -1;
            float mostAfterOrder = 0f, afterRaze = 0f;
            for (int f = 0; f < 60 * 600 && razed < 0; f++)
            {
                int before = W.TickNumber;
                // A tick a frame while the building is worn down; 60 frames a second from the order on.
                Frame(ordered < 0 && !(hit > 0 && hp <= hit) ? 0.05 : FrameSeconds);
                if (W.TickNumber == before) continue;
                bool alive = W.Buildings.IsAlive(bh);
                if (alive && W.Buildings.Hp[b] < hp)
                {
                    hit = hp - W.Buildings.Hp[b];
                    lastHit = W.TickNumber;
                    hp = W.Buildings.Hp[b];
                }
                // One hit left: the killing hit lands one cooldown after the last; order this Ram a little before it (it drives
                // 0.3 m and plants: its windup spans the killing hit; measured below, not assumed).
                if (ordered < 0 && hit > 0 && hp <= hit && W.TickNumber == lastHit + _attack.CooldownTicks - 7)
                {
                    ordered = W.TickNumber;
                    Sim.Enqueue(Command.Attack(0, Handle(ram), bh, true));
                }
                if (ordered >= 0) mostAfterOrder = Math.Max(mostAfterOrder, Units.ShownSwing(ram));
                if (!alive) razed = W.TickNumber;
            }
            int windupAtRaze = U.WindupTicks[ram];
            for (int f = 0; f < 60 * 3; f++) { Frame(FrameSeconds); afterRaze = Math.Max(afterRaze, Offset(ram).Length()); }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(8) target razed by another Ram during the windup: ordered at tick {ordered}, razed at tick {razed}; the log's share before the raze at most {mostAfterOrder:F3}, after it at most {afterRaze:F5} m from rest (windup left {windupAtRaze}, note {Units.NoteOf(W, ram)})"));
            Check(ordered >= 0 && razed > ordered && mostAfterOrder > 0f && mostAfterOrder < 1f && afterRaze == 0f, $"(8) razed: ordered {ordered}, razed {razed}, before {mostAfterOrder}, after {afterRaze}");
            Free(killer);
            Free(ram);
        }
    }

    // ---- (9) ----

    // Every triangle of a mesh in the model's frame (scale 1), the node posed at `pose` under `parentToModel`.
    private static List<Vector3> Triangles(Mesh mesh, Transform3D toModel)
    {
        var tris = new List<Vector3>();
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            Godot.Collections.Array a = mesh.SurfaceGetArrays(s);
            Vector3[] v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int[] idx = a[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (idx.Length == 0) { idx = new int[v.Length]; for (int i = 0; i < idx.Length; i++) idx[i] = i; }
            foreach (int i in idx) tris.Add(toModel * v[i]);
        }
        return tris;
    }

    // Whether segment p-q crosses triangle a-b-c strictly inside both (Moller-Trumbore with a margin, so touching is no crossing).
    private static bool Crosses(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
    {
        const float eps = 1e-4f;
        Vector3 d = q - p, e1 = b - a, e2 = c - a, h = d.Cross(e2);
        float det = e1.Dot(h);
        if (MathF.Abs(det) < 1e-9f) return false;
        float inv = 1f / det;
        Vector3 s = p - a;
        float u = s.Dot(h) * inv;
        if (u < eps || u > 1f - eps) return false;
        Vector3 qv = s.Cross(e1);
        float v = d.Dot(qv) * inv;
        if (v < eps || u + v > 1f - eps) return false;
        float t = e2.Dot(qv) * inv;
        return t > eps && t < 1f - eps;
    }

    private static int CrossCount(List<Vector3> edgesOf, List<Vector3> facesOf)
    {
        int n = 0;
        for (int i = 0; i + 2 < edgesOf.Count; i += 3)
            for (int e = 0; e < 3; e++)
            {
                Vector3 p = edgesOf[i + e], q = edgesOf[i + (e + 1) % 3];
                for (int j = 0; j + 2 < facesOf.Count; j += 3)
                    if (Crosses(p, q, facesOf[j], facesOf[j + 1], facesOf[j + 2])) n++;
            }
        return n;
    }

    private void GeometryRow()
    {
        UnitModels models = Units.Models!;
        Node3D inst = models.Instantiate(_ram, out MeshInstance3D body);
        var log = inst.GetNode<MeshInstance3D>(_parts.Hang!);
        Transform3D bodyToModel = models.BodyToRoot(_ram);
        List<Vector3> bodyTris = Triangles(body.Mesh, bodyToModel);
        var counts = new List<string>();
        int total = 0;
        foreach (float share in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            List<Vector3> logTris = Triangles(log.Mesh, _parts.HangParentToModel * _parts.HangPose(share));
            int n = CrossCount(logTris, bodyTris) + CrossCount(bodyTris, logTris);
            total += n;
            counts.Add(string.Create(CultureInfo.InvariantCulture, $"{share:0.##}: {n}"));
        }
        inst.Free();
        GD.Print($"(9) the log against the body in the model's frame ({bodyTris.Count / 3} body triangles): edges crossing a face at shares {string.Join(", ", counts)}");
        Check(total == 0, $"(9) the log passes through the body: {string.Join(", ", counts)}");
    }

    private void RampRows()
    {
        int r = Spawn(0, _ram, FarSpot(30f, 8));
        UnitModels models = Units.Models!;
        int placed = 0, off = 0;
        float worst = 0f;
        // The log's pose in the model's frame, as drawn, against the pose on flat ground (its rest pose: the Ram idles here).
        void Measure()
        {
            Node3D model = Units.ModelOf(r)!, log = Units.HangNodeOf(r)!;
            Transform3D rel = model.GlobalTransform.AffineInverse() * log.GlobalTransform;
            Transform3D want = _parts.HangParentToModel * _parts.HangPose(Units.ShownSwing(r));
            float d = (rel.Origin - want.Origin).Length() + (rel.Basis.X - want.Basis.X).Length() + (rel.Basis.Y - want.Basis.Y).Length() + (rel.Basis.Z - want.Basis.Z).Length();
            worst = Math.Max(worst, d);
            if (d > 1e-4f) off++;
            placed++;
        }
        var ramps = Ramps();
        int tilted = 0;
        foreach ((NVector2 mid, NVector2 up, float half, float width) in ramps)
            for (int k = 0; k < 4; k++)
            {
                Place(r, mid, MathF.Atan2(up.Y, up.X) + k * MathF.PI / 2f);
                Tick();
                Units.Sync(W, 1f, 0f);
                if (Units.ShownTilt(r) != Vector3.Zero) tilted++;
                Measure();
            }
        var rng = new Random(3605);
        for (int k = 0; k < 2000 && ramps.Count > 0; k++)
        {
            var (mid, up, half, width) = ramps[rng.Next(ramps.Count)];
            NVector2 side = new(-up.Y, up.X);
            NVector2 at = mid + up * ((float)rng.NextDouble() * 2f - 1f) * (half + 3f) + side * ((float)rng.NextDouble() - 0.5f) * width;
            if (!W.NavGrid.IsPassable((int)(at.X / Rts.Sim.Map.MapConstants.CellSize), (int)(at.Y / Rts.Sim.Map.MapConstants.CellSize))) continue;
            Place(r, at, (float)(rng.NextDouble() * MathF.Tau));
            Units.Sync(W, 1f, 0f);
            Measure();
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(9) on {ramps.Count} ramps' middles at four facings ({tilted} drawn tilted) and at seeded random placements on and beside them: {placed} placements, the log's pose in the tilted model off its flat-ground pose by at most {worst:E2} on {off}"));
        Check(placed > 100 && tilted > 0 && off == 0, $"(9) ramps: {placed} placed, {tilted} tilted, {off} off (worst {worst})");
        Free(r);
    }

    private void WreckPoolRow()
    {
        Tick();
        Units.Sync(W, 0.5f, 0f);
        Combat.Sync(W, 0.5f);
        NVector2 spot = FarSpot(30f, 10);
        var deaths = new DeathEvent[70];
        for (int k = 0; k < 70; k++)
            deaths[k] = new DeathEvent(new EntityHandle(0, 1), false, _ram, 0, 1, spot + new NVector2((k % 10) * 2.6f - 12f, (k / 10) * 3f - 10f + 0.17f));
        int before = Combat.WrecksShownOf(_ram);
        Combat.AddDeaths(W, deaths, W.TickNumber);
        Units.Sync(W, 0.5f, 0f);
        Combat.Sync(W, 0.5f);
        int wrecks = Combat.WrecksShownOf(_ram), discs = 0;
        for (int i = 0; i < Combat.Markers.Capacity; i++) if (Combat.Markers.Active[i] && Combat.MarkerShown(i) == 1) discs++;
        GD.Print($"(9) 70 Ram deaths in one tick (after {before} Ram wrecks): Ram wrecks {wrecks} of {CombatViews.WreckCapacity}, discs {discs}");
        Check(wrecks == CombatViews.WreckCapacity && discs >= 70 - (CombatViews.WreckCapacity - before), $"(9) pool: {wrecks} wrecks, {discs} discs");
        int end = W.TickNumber + DeathMarkers.UnitLifetimeTicks + 1;
        while (W.TickNumber < end) Tick();
        Units.Sync(W, 0.5f, 0f);
        Combat.Sync(W, 0.5f);
    }

    // ---- (M) ----

    private void AllocationRow()
    {
        var rams = new List<int>();
        var buildings = new List<int>();
        // Eight buildings with five Rams each, close in (a building with ten fell inside the measure).
        for (int g = 0; g < 8; g++)
        {
            NVector2 spot = FarSpot(22f, 8);
            int b = SpawnTargetBuilding(1, spot);
            if (b < 0) continue;
            buildings.Add(b);
            float half = HalfWidth(b);
            for (int k = 0; k < 5; k++)
            {
                float a = k * MathF.Tau / 5f;
                int r = Spawn(0, _ram, spot + new NVector2(MathF.Cos(a), MathF.Sin(a)) * (half * 1.5f + 2f));
                rams.Add(r);
                Sim.Enqueue(Command.Attack(0, Handle(r), BuildingHandle(b), true));
            }
        }
        for (int f = 0; f < 60 * 3; f++) Frame(FrameSeconds);
        long bytes = 0;
        int swinging = 0;
        for (int f = 0; f < 360; f++)
        {
            Runner.FixedFrameDelta = FrameSeconds;
            Runner._Process(FrameSeconds);
            long start = GC.GetAllocatedBytesForCurrentThread();
            Units._Process(FrameSeconds);
            Combat._Process(FrameSeconds);
            Shots._Process(FrameSeconds);
            bytes += GC.GetAllocatedBytesForCurrentThread() - start;
            foreach (int r in rams) if (U.Alive[r] && Units.ShownSwing(r) > 0f) swinging++;
        }
        GD.Print($"(M) {rams.Count} Rams battering {buildings.Count} buildings: 360 frames of the three views allocated {bytes} bytes ({swinging} Ram frames with the log away from rest)");
        Check(rams.Count == 40 && swinging > 360 && bytes == 0, $"(M) {rams.Count} Rams, {swinging} swinging, {bytes} bytes");
        foreach (int r in rams) Free(r);
    }

    // ---- (F) ----

    private async Task ForgedRow()
    {
        // A copy of the data folder with the Ram's windup 0.6 s and cooldown 1.5 s (the data's own units, seconds).
        string src = ProjectSettings.GlobalizePath("res://data");
        string dir = Path.Combine(Path.GetTempPath(), $"m6v36-ramlog-{OS.GetProcessId()}");
        string key = Data.Units[_ram].Key;
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            foreach (string f in Directory.GetFiles(src, "*.json", SearchOption.AllDirectories))
            {
                string to = Path.Combine(dir, Path.GetRelativePath(src, f));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(f, to);
            }
            bool written = false;
            foreach (string f in Directory.GetFiles(Path.Combine(dir, "factions"), "units.json", SearchOption.AllDirectories))
            {
                JsonNode doc = JsonNode.Parse(File.ReadAllText(f))!;
                foreach (JsonNode? u in doc["units"]!.AsArray())
                {
                    if ((string?)u!["id"] != key) continue;
                    u["attack"]!["windup"] = 0.6;
                    u["attack"]!["cooldown"] = 1.5;
                    written = true;
                }
                if (written) { File.WriteAllText(f, doc.ToJsonString()); break; }
            }
            DataLoadResult forged = DataLoader.LoadAll(dir);
            if (!Check(written && forged.Ok, $"(F) the forged copy: written {written}, loads {forged.Ok}")) return;
            GameData shipped = Data;
            Data = forged.Data!;
            AttackDef attack = Data.Units[_ram].Attack;
            StartMatch(fog: false, drive: true);
            NVector2 spot = FarSpot(40f, 10);
            int b = SpawnTargetBuilding(1, spot);
            int r = Spawn(0, _ram, spot + new NVector2(HalfWidth(b) + 3f, 0f));
            Sim.Enqueue(Command.Attack(0, Handle(r), BuildingHandle(b), true));
            var hits = new List<int>();
            var windups = new List<int>();
            int hp = W.Buildings.Hp[b], lastTick = W.TickNumber, offFunction = 0, notRestBefore = 0, prevWindup = 0;
            float worstForemost = 1f, prevShare = 0f;
            var frames = new List<(int Tick, float Share)>();
            for (int f = 0; f < 60 * 30 && hits.Count < 4; f++)
            {
                Frame(FrameSeconds);
                if (W.TickNumber != lastTick)
                {
                    if (W.Buildings.IsAlive(BuildingHandle(b)) && W.Buildings.Hp[b] < hp) hits.Add(W.TickNumber);
                    if (W.Buildings.IsAlive(BuildingHandle(b))) hp = W.Buildings.Hp[b];
                    lastTick = W.TickNumber;
                }
                int windup = U.WindupTicks[r];
                if (windup == attack.WindupTicks && prevWindup != attack.WindupTicks)
                {
                    windups.Add(W.TickNumber);
                    if (windups.Count > 1 && prevShare != 0f) notRestBefore++;
                }
                prevWindup = windup;
                if (!AtFunction(r, (float)Runner.Alpha, out _)) offFunction++;
                prevShare = Units.ShownSwing(r);
                frames.Add((W.TickNumber, prevShare));
            }
            foreach (int h in hits)
            {
                float most = 0f;
                foreach (var fr in frames) if (Math.Abs(fr.Tick - h) <= 1) most = Math.Max(most, fr.Share);
                worstForemost = Math.Min(worstForemost, most);
            }
            var gaps = new List<int>();
            for (int k = 1; k < hits.Count; k++) gaps.Add(hits[k] - hits[k - 1]);
            int firstLag = hits.Count > 0 && windups.Count > 0 ? hits[0] - windups[0] : -1;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(F) the forged Ram (windup {attack.WindupTicks} ticks, cooldown {attack.CooldownTicks}; shipped {shipped.Units[_ram].Attack.WindupTicks} / {shipped.Units[_ram].Attack.CooldownTicks}): windups from ticks {string.Join(", ", windups)}, hits at {string.Join(", ", hits)} (a hit {firstLag} ticks after its windup began, {string.Join(" / ", gaps)} ticks apart); frames off the function {offFunction}; foremost within one tick of each hit at least {worstForemost:F4}; windups with the log away from rest the frame before {notRestBefore}"));
            Check(hits.Count >= 3 && firstLag == attack.WindupTicks && gaps.TrueForAll(g => g == attack.CooldownTicks) && offFunction == 0 && worstForemost >= 0.999f && notRestBefore == 0,
                $"(F) hits {hits.Count}, lag {firstLag}, gaps {string.Join("/", gaps)}, off {offFunction}, foremost {worstForemost}, not at rest {notRestBefore}");
            await EndMatch();
            Data = shipped;
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
