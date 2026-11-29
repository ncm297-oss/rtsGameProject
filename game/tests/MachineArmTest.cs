using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
/// M6-V35 criteria 3, 4, 6 and 8: the Catapult's arm (the rigid model type whose file has a swing; no unit id literal) swung
/// by the view from the sim's swing, through the real runner and views (frames stepped by the scene at 60 a second, the
/// runner's clock on a fixed frame).
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/MachineArmTest.tscn</c>; prints "MACHINE
/// ARM TEST PASS" or FAIL lines. Rows:
/// <list type="bullet">
/// <item>(A) three shots at an enemy building at game speeds 1, 2 and 0.5, 60 frames a second, the arm's angle read every frame:
/// at rest before the first windup; at the stop beam (within 3 degrees) on every frame of each release tick; back at rest
/// (within 1 degree) on the last frame before each next windup; never beyond rest or the beam; three releases; the largest
/// change between two frames printed (checked under 25 degrees at speed 1).</item>
/// <item>(P) the real engine frames, the tree paused mid-swing: the angle and the tick stand still for 30 frames.</item>
/// <item>(L) a save at every tick of the first shot cycle, loaded into a fresh view: the angle within 2 degrees of the live
/// view's at that tick (alpha 0.5); and two real loaded matches (<c>Match.StartLoaded</c>), mid-windup and mid-return.</item>
/// <item>(R) the recording of (A) played back as a replay match (<c>Match.StartReplay</c>), one tick a frame: the same angle at
/// every tick as live (alpha 0.5), the playback never stopping on a mismatch.</item>
/// <item>(6) never attacked; its target freed mid-windup; Stop mid-windup; the machine freed mid-windup and mid-return (its
/// slot's next Catapult first drawn at rest with its stone in the bucket); with fog, an enemy Catapult leaving the local
/// player's sight mid-swing and coming back mid-return (drawn at the swing's place, not a stale one): the arm is never away
/// from rest longer than one cooldown, and after a swing given up it does not swing again until a new windup.</item>
/// <item>(M) criterion 8: 40 Catapults firing (each at a held dummy kept alive), the three views' frames allocate 0 bytes over 360 steady frames (a shot cycle);
/// 40 machine deaths in one tick (the views' death hook) allocate 0 bytes.</item>
/// </list>
/// </remarks>
public partial class MachineArmTest : MachineSceneBase
{
    private const string Tag = "MACHINE ARM TEST";
    private const double FrameSeconds = 1.0 / 60.0;
    private int _building = -1;
    private float _stop;
    private AttackDef _attack = null!;
    // (R): per tick of (A), the drawn angle of the Catapult in play at alpha 0.5, and its slot.
    private readonly Dictionary<int, (int Slot, float Angle)> _liveByTick = new();
    private int _firstWrite = -1;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            if (Check(Swinger >= 0, "no rigidModels type has a swing"))
            {
                _attack = Data.Units[Swinger].Attack;
                StartMatch(fog: false, record: true, drive: true);
                _stop = Units.Models!.SwingDegrees(Swinger);
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"(A) {Data.Units[Swinger].Key}: swing {_stop:F1} deg, windup {_attack.WindupTicks} ticks, cooldown {_attack.CooldownTicks} ticks, back at rest after {UnitViews.SwingReturnTicks(_attack.WindupTicks, _attack.CooldownTicks):F0} ticks"));
                NVector2 spot = FlatSpot(reach: 10);
                _building = SpawnTargetBuilding(1, spot + new NVector2(-12f, 0f));
                if (Check(_building >= 0, "(A) no target building"))
                {
                    foreach (double speed in new[] { 1.0, 2.0, 0.5 }) await ThreeShots(spot + new NVector2(4f, 0f), speed);
                    Replay replay = Runner.Recorder!.ToReplay();
                    int lastLive = W.TickNumber;
                    await LoadRows(spot + new NVector2(4f, 0f));
                    await ReplayRows(replay, lastLive);
                    await PauseRow(spot + new NVector2(4f, 0f));
                    await CaseRows(spot);
                    await AllocationRows();
                }
                await EndMatch();
                StartMatch(fog: true, drive: true);
                await SightRow();
                await EndMatch();
            }
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"{Tag}: ran {watch.Elapsed.TotalSeconds:F1} s"));
        Finish(Tag);
    }

    // ---- driving ----

    /// <summary>One frame at 60 a second through the real runner (its clock on a fixed frame) and the three views' own frames.</summary>
    private void Frame()
    {
        Runner.FixedFrameDelta = FrameSeconds;
        Runner._Process(FrameSeconds);
        Units._Process(FrameSeconds);
        Combat._Process(FrameSeconds);
        Shots._Process(FrameSeconds);
    }

    // The enemy building with the most hit points of player `player`'s faction, its footprint centred on `centre`; its slot.
    private int SpawnTargetBuilding(int player, NVector2 centre)
    {
        int faction = W.Config.Seats[player].Faction, type = -1;
        for (int b = 0; b < Data.Buildings.Length; b++)
            if (Data.Buildings[b].Faction == faction && (type < 0 || Data.Buildings[b].Hp > Data.Buildings[type].Hp)) type = b;
        BuildingDef def = Data.Buildings[type];
        var anchor = centre - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
        Sim.Enqueue(Command.SpawnBuilding(player, type, anchor));
        Tick();
        Tick();
        for (int i = 0; i < W.Buildings.Capacity; i++)
            if (W.Buildings.Alive[i] && W.Buildings.Owner[i] == player) return i;
        W.NavGrid.WorldToCell(anchor, out int ax, out int ay);
        GD.Print($"(A) {def.Key} refused at anchor ({anchor.X}, {anchor.Y}) cell ({ax}, {ay}): fits {W.Buildings.Fits(type, ay * W.NavGrid.Width + ax)}");
        return -1;
    }

    private EntityHandle BuildingHandle(int slot) => new(slot, W.Buildings.Generation[slot]);

    // Shots `attacker` fired on the last tick (a projectile of its still at its launch point: one moves from the next tick).
    private int ShotsFrom(EntityHandle attacker)
    {
        int n = 0;
        ProjectileStore p = W.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && ShotEnds.Of(p, k).Attacker == attacker && p.Position[k] == p.PrevPosition[k]) n++;
        return n;
    }

    private float Angle(int slot) => Units.ShownSwingDegrees(slot);

    // ---- (A) ----

    private record struct FrameRow(int Tick, double Alpha, int Windup, float Angle, bool Hidden);

    private async Task ThreeShots(NVector2 at, double speed)
    {
        Runner.GameSpeed = speed;
        int c = Spawn(0, Swinger, at);
        if (!Check(c >= 0, $"(A) x{speed}: no spawn")) return;
        EntityHandle h = Handle(c);
        Sim.Enqueue(Command.Attack(0, h, BuildingHandle(_building), true));
        var rows = new List<FrameRow>();
        var releases = new List<int>();
        int lastTick = W.TickNumber, afterThird = -1;
        float span = UnitViews.SwingReturnTicks(_attack.WindupTicks, _attack.CooldownTicks);
        for (int f = 0; f < 60 * 120 && (afterThird < 0 || W.TickNumber < afterThird); f++)
        {
            Frame();
            if (W.TickNumber != lastTick)
            {
                // The ticks this frame ran (the runner's Ticked already noted them); a new shot marks its release tick.
                if (ShotsFrom(h) > 0)
                {
                    releases.Add(W.TickNumber);
                    // Past the third return, before a fourth windup would begin.
                    if (releases.Count == 3) afterThird = W.TickNumber + _attack.CooldownTicks - _attack.WindupTicks - 2;
                }
                if (speed == 1.0)
                {
                    // (R): the angle at this tick, alpha 0.5, then the frame's own drawing again.
                    Units.Sync(W, 0.5f, 0f);
                    _liveByTick[W.TickNumber] = (c, Angle(c));
                    Units.Sync(W, (float)Runner.Alpha, 0f);
                }
                lastTick = W.TickNumber;
            }
            rows.Add(new FrameRow(W.TickNumber, Runner.Alpha, U.WindupTicks[c], Angle(c), Units.ShotHidden(c)));
        }
        // Each release tick, and the tick its swing began (W ticks before).
        float worstRelease = 0f, worstBefore = 0f, worstJump = 0f, beyond = 0f;
        int releaseFrames = 0, restBefore = -1;
        for (int k = 0; k < rows.Count; k++)
        {
            FrameRow r = rows[k];
            if (releases.Contains(r.Tick)) { releaseFrames++; worstRelease = Math.Max(worstRelease, MathF.Abs(r.Angle - _stop)); }
            beyond = Math.Max(beyond, Math.Max(r.Angle - 0f, _stop - r.Angle) > MathF.Abs(_stop) ? Math.Max(r.Angle, _stop - r.Angle - MathF.Abs(_stop)) : 0f);
            if (k > 0) worstJump = Math.Max(worstJump, MathF.Abs(r.Angle - rows[k - 1].Angle));
            // The last frame before a swing's first tick (its windup at the data's), after the first swing.
            if (k + 1 < rows.Count && rows[k + 1].Windup == _attack.WindupTicks && r.Windup != _attack.WindupTicks)
            {
                worstBefore = Math.Max(worstBefore, MathF.Abs(r.Angle));
                if (restBefore < 0) restBefore = k;
            }
        }
        bool restAtStart = true;
        for (int k = 0; k < rows.Count && rows[k].Windup == 0 && (releases.Count == 0 || rows[k].Tick < releases[0]); k++) restAtStart &= rows[k].Angle == 0f;
        string sp = speed.ToString("0.#", CultureInfo.InvariantCulture);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(A) x{sp}: the target building at {W.Buildings.Hp[_building]} hp; {rows.Count} frames, releases at ticks {string.Join(", ", releases)}; on the {releaseFrames} release frames at most {worstRelease:F2} deg off the beam; at most {worstBefore:F3} deg off rest on the frame before each windup; at most {beyond:F3} deg beyond either end; largest change between two frames {worstJump:F2} deg"));
        Check(releases.Count == 3, $"(A) x{sp}: {releases.Count} releases, want 3");
        Check(restAtStart, $"(A) x{sp}: the arm moved before the first windup");
        Check(releaseFrames >= 3 && worstRelease <= 3f, $"(A) x{sp}: release frames {releaseFrames}, {worstRelease} deg off the beam");
        Check(restBefore >= 0 && worstBefore <= 1f, $"(A) x{sp}: {worstBefore} deg off rest before a windup");
        Check(beyond == 0f, $"(A) x{sp}: {beyond} deg beyond rest or the beam");
        if (speed == 1.0) Check(worstJump < 25f, $"(A) x1: {worstJump} deg between two frames");
        bool hiddenOk = true;
        foreach (FrameRow r in rows) hiddenOk &= r.Hidden == (r.Windup == 0 && r.Angle != 0f && releases.Exists(t => r.Tick >= t && r.Tick < t + span));
        Check(hiddenOk, $"(A) x{sp}: the stone in the bucket is hidden other than from a release until the arm is back at rest");
        // The scene's first write to the sim's state (a recording can't hold it): the replay is compared up to here.
        if (_firstWrite < 0) _firstWrite = W.TickNumber;
        Free(c);
        Runner.GameSpeed = 1.0;
        await Frames(1);
    }

    // ---- (L) ----

    private async Task LoadRows(NVector2 at)
    {
        int c = Spawn(0, Swinger, at);
        EntityHandle h = Handle(c);
        Sim.Enqueue(Command.Attack(0, h, BuildingHandle(_building), true));
        float worst = 0f;
        int saves = 0, swingStart = -1, end = -1;
        string worstAt = "";
        uint[] rgb = MatchNode.PlayerRgb;
        for (int f = 0; f < 60 * 30 && (end < 0 || W.TickNumber < end); f++)
        {
            int before = W.TickNumber;
            Frame();
            if (W.TickNumber == before) continue;
            if (swingStart < 0 && U.WindupTicks[c] == _attack.WindupTicks) { swingStart = W.TickNumber; end = swingStart + _attack.CooldownTicks; }
            if (swingStart < 0) continue;
            // Every tick of the cycle: saved, loaded, drawn by a fresh view at alpha 0.5, against the live view at alpha 0.5.
            Units.Sync(W, 0.5f, 0f);
            float live = Angle(c);
            Simulation? loaded = SaveLoad();
            if (!Check(loaded != null, $"(L) tick {W.TickNumber}: save / load failed")) break;
            var fresh = new UnitViews();
            AddChild(fresh);
            fresh.Bind(Data, loaded!.World.Units.Capacity, rgb);
            fresh.Sync(loaded.World, 0.5f, 0f);
            float after = fresh.ShownSwingDegrees(c);
            if (MathF.Abs(after - live) > worst || float.IsNaN(after)) { worst = float.IsNaN(after) ? float.PositiveInfinity : MathF.Abs(after - live); worstAt = string.Create(CultureInfo.InvariantCulture, $"tick {W.TickNumber} (live {live:F2}, loaded {after:F2})"); }
            saves++;
            RemoveChild(fresh);
            fresh.QueueFree();
            Units.Sync(W, (float)Runner.Alpha, 0f);
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(L) {saves} saves over one shot cycle, each loaded into a fresh view: at most {worst:F3} deg from the live arm, at {worstAt}"));
        Check(saves >= _attack.CooldownTicks && worst <= 2f, $"(L) {saves} saves, {worst} deg from the live arm at {worstAt}");

        // Two real loaded matches: mid-windup and mid-return of the next swing.
        float span = UnitViews.SwingReturnTicks(_attack.WindupTicks, _attack.CooldownTicks);
        foreach (string when in new[] { "mid-windup", "mid-return" })
        {
            for (int f = 0; f < 60 * 30; f++)
            {
                Frame();
                int since = _attack.CooldownTicks - _attack.WindupTicks - U.CooldownTicks[c];
                bool hit = when == "mid-windup" ? U.WindupTicks[c] == _attack.WindupTicks / 2 : U.WindupTicks[c] == 0 && since == (int)(span / 2);
                if (hit) break;
            }
            Units.Sync(W, 0.5f, 0f);
            float live = Angle(c);
            Simulation? loaded = SaveLoad();
            if (!Check(loaded != null, $"(L) {when}: save / load failed")) continue;
            var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
            AddChild(other);
            other.StartLoaded(Data, loaded!, LaunchOptions.Parse(new[] { "--mute", "--no-fog" }), "machine-arm-test.sav");
            other.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Disabled;
            var views = other.GetNode<UnitViews>("World3D/UnitViews");
            views.Sync(loaded!.World, 0.5f, 0f);
            float after = views.ShownSwingDegrees(c);
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(L) {when} at tick {W.TickNumber}: live {live:F2} deg, the loaded match {after:F2} deg"));
            Check(MathF.Abs(after - live) <= 2f && MathF.Abs(live) > 1f, $"(L) {when}: live {live}, loaded {after}");
            RemoveChild(other);
            other.QueueFree();
            await Frames(1);
            Units.Sync(W, (float)Runner.Alpha, 0f);
        }
        Free(c);
    }

    private Simulation? SaveLoad()
    {
        using var stream = new MemoryStream();
        if (!Sim.TrySave(stream, out _)) return null;
        stream.Position = 0;
        return Simulation.TryLoad(Data, stream, out Simulation? loaded, out _) ? loaded : null;
    }

    // ---- (R) ----

    private async Task ReplayRows(Replay replay, int lastLive)
    {
        var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(other);
        ReplayError refused = other.StartReplay(Data, replay, LaunchOptions.Parse(new[] { "--mute", "--no-fog" }), "machine-arm-test.rts-replay");
        if (!Check(refused == ReplayError.None, $"(R) the recording refused: {refused}")) { other.QueueFree(); return; }
        var runner = other.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        runner.FixedFrameDelta = 0.05;
        var views = other.GetNode<UnitViews>("World3D/UnitViews");
        World pw = runner.Simulation!.World;
        int compared = 0, differ = 0;
        float worst = 0f;
        string worstAt = "";
        while (runner.PlaybackState == PlaybackState.Playing && pw.TickNumber < Math.Min(lastLive, _firstWrite))
        {
            int before = pw.TickNumber;
            runner._Process(0.05);
            if (pw.TickNumber == before) continue;
            if (!_liveByTick.TryGetValue(pw.TickNumber, out var live)) continue;
            views.Sync(pw, 0.5f, 0f);
            float played = views.ShownSwingDegrees(live.Slot);
            compared++;
            float d = float.IsNaN(played) ? float.PositiveInfinity : MathF.Abs(played - live.Angle);
            if (d > 0f) differ++;
            if (d > worst) { worst = d; worstAt = string.Create(CultureInfo.InvariantCulture, $"tick {pw.TickNumber} (live {live.Angle:F3}, replay {played:F3})"); }
        }
        // The scene freed the speed-1 Catapult (a write no recording holds) at _firstWrite: a checkpoint after it may mismatch.
        bool stoppedLate = runner.PlaybackError == ReplayError.None || pw.TickNumber > _firstWrite;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) the replay of (A) at x1 (ticks to {_firstWrite}, where the scene first wrote the sim): {compared} ticks compared, {differ} differ, at most {worst:F4} deg {worstAt}; playback {runner.PlaybackState} ({runner.PlaybackError}) at tick {pw.TickNumber}"));
        Check(compared >= _liveByTick.Count - 1 && compared > 200 && differ == 0 && stoppedLate, $"(R) {compared} of {_liveByTick.Count} ticks compared, {differ} differ (worst {worst} at {worstAt}), {runner.PlaybackError} at tick {pw.TickNumber}");
        RemoveChild(other);
        other.QueueFree();
        await Frames(1);
    }

    // ---- (P) ----

    private async Task PauseRow(NVector2 at)
    {
        int c = Spawn(0, Swinger, at);
        Sim.Enqueue(Command.Attack(0, Handle(c), BuildingHandle(_building), true));
        // The engine's own frames: the runner and the views process as in a match.
        ProcessMode = ProcessModeEnum.Always;
        // The match pauses as in the game (the scene itself keeps running to read it).
        MatchNode.ProcessMode = ProcessModeEnum.Pausable;
        Runner.FixedFrameDelta = null;
        Runner.ProcessMode = ProcessModeEnum.Inherit;
        bool paused = false, still = true;
        float angle = 0f;
        int tick = 0;
        for (int f = 0; f < 60 * 20 && !paused; f++)
        {
            await Frames(1);
            float share = Units.ShownSwing(c);
            if (share > 0.05f && share < 0.95f)
            {
                GetTree().Paused = true;
                paused = true;
                angle = Angle(c);
                tick = W.TickNumber;
            }
        }
        for (int f = 0; f < 30 && paused; f++)
        {
            await Frames(1);
            still &= Angle(c) == angle && W.TickNumber == tick;
        }
        GetTree().Paused = false;
        Runner.ProcessMode = ProcessModeEnum.Disabled;
        MatchNode.ProcessMode = ProcessModeEnum.Inherit;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(P) paused mid-swing at {angle:F2} deg (tick {tick}): still for 30 frames {still}"));
        Check(paused && still, $"(P) paused {paused}, still {still}");
        Free(c);
    }

    // ---- (6) ----

    // A flat spot at least `far` m from every live building and unit (so no other enemy is in reach).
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

    // An enemy dummy (the other rigid type, which takes buildings only, so it never fights back) held where it stands.
    private int Dummy(NVector2 at)
    {
        int d = Spawn(1, Still, at);
        Sim.Enqueue(Command.HoldPosition(1, Handle(d)));
        return d;
    }

    private void KeepAlive(int dummy)
    {
        if (dummy >= 0 && U.Alive[dummy]) U.Hp[dummy] = W.MaxHp(dummy);
    }

    private async Task CaseRows(NVector2 unused)
    {
        NVector2 spot = FarSpot(45f, 8);
        NVector2 at = spot + new NVector2(5f, 0f);
        float cooldown = _attack.CooldownTicks / (float)SimConstants.TicksPerSecond;

        // Never attacked.
        int idle = Spawn(0, Swinger, at);
        float idleWorst = 0f;
        for (int f = 0; f < 300; f++) { Frame(); idleWorst = Math.Max(idleWorst, MathF.Abs(Angle(idle))); }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(6) never attacked: at most {idleWorst:F3} deg off rest over 300 frames"));
        Check(idleWorst == 0f, $"(6) never attacked: {idleWorst} deg off rest");
        Free(idle);

        // Its target freed mid-windup; Stop mid-windup.
        foreach (string how in new[] { "target freed mid-windup", "Stop mid-windup" })
        {
            int c = Spawn(0, Swinger, at);
            EntityHandle h = Handle(c);
            int target = Dummy(spot + new NVector2(-8f, 0f));
            Sim.Enqueue(Command.Attack(0, h, Handle(target), false));
            int given = -1;
            bool again = false;
            float away = 0f, longest = 0f, afterGiven = 0f;
            for (int f = 0; f < 60 * 12; f++)
            {
                Frame();
                KeepAlive(target);
                if (given < 0 && U.WindupTicks[c] == _attack.WindupTicks / 2)
                {
                    given = W.TickNumber;
                    if (how.StartsWith("target", StringComparison.Ordinal)) U.Free(Handle(target));
                    else Sim.Enqueue(Command.Stop(0, h));
                }
                // A Catapult told to Stop picks its target up again once its cooldown is over (a new windup): measured to there.
                again |= given >= 0 && W.TickNumber > given + 2 && U.WindupTicks[c] > 0;
                float a = MathF.Abs(Angle(c));
                away = a > 0f ? away + (float)FrameSeconds : 0f;
                longest = Math.Max(longest, away);
                // Two ticks after it was given up (the order applies on the next tick), until a new windup: at rest.
                if (given >= 0 && !again && W.TickNumber > given + 2) afterGiven = Math.Max(afterGiven, a);
                if (again || (given >= 0 && W.TickNumber > given + _attack.CooldownTicks + 20)) break;
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(6) {how} (tick {given}): away from rest at most {longest:F2} s at a stretch; after it was given up, until the cooldown ran out, at most {afterGiven:F3} deg off rest"));
            Check(given >= 0 && longest <= cooldown && afterGiven == 0f, $"(6) {how}: given up at {given}, {longest} s away from rest, {afterGiven} deg after");
            Free(c);
            if (target >= 0 && U.Alive[target]) Free(target);
        }

        // The machine freed mid-windup and mid-return: its slot's next Catapult first drawn at rest, its stone in the bucket.
        float span = UnitViews.SwingReturnTicks(_attack.WindupTicks, _attack.CooldownTicks);
        foreach (string when in new[] { "mid-windup", "mid-return" })
        {
            int c = Spawn(0, Swinger, at);
            int target = Dummy(spot + new NVector2(-8f, 0f));
            Sim.Enqueue(Command.Attack(0, Handle(c), Handle(target), false));
            bool hit = false;
            for (int f = 0; f < 60 * 12 && !hit; f++)
            {
                Frame();
                KeepAlive(target);
                int since = _attack.CooldownTicks - _attack.WindupTicks - U.CooldownTicks[c];
                hit = when == "mid-windup" ? U.WindupTicks[c] == _attack.WindupTicks / 2 : U.WindupTicks[c] == 0 && since == (int)(span / 2);
            }
            float before = Angle(c);
            bool hiddenBefore = Units.ShotHidden(c);
            U.Free(Handle(c));
            Frame();
            bool gone = !Units.IsShown(c);
            int next = Spawn(0, Swinger, at);
            Frame();
            Node3D? swing = Units.SwingNodeOf(next);
            UnitModels.Parts parts = Units.Models!.PartsOf(Swinger)!;
            bool rest = next == c && Angle(next) == 0f && swing != null && swing.Transform.IsEqualApprox(parts.SwingPose(0f)) && !Units.ShotHidden(next) && Units.ShotNodeOf(next)!.Visible;
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(6) freed {when} at {before:F1} deg (stone hidden {hiddenBefore}): hidden the next frame {gone}; slot {c} taken by {(next == c ? "the" : "another")} next Catapult ({next}), first drawn at rest with its stone {rest}"));
            Check(Math.Abs(before) > 1f && gone && rest, $"(6) freed {when}: before {before}, gone {gone}, the next one at rest {rest}");
            Free(next);
            Free(target);
        }
        await Frames(1);
    }

    // ---- (6) leaving and coming back into sight, with fog ----

    private async Task SightRow()
    {
        NVector2 spot = FlatSpot(reach: 12);
        // The local player (0) watches an enemy Catapult (1) throwing at a player-0 unit 20 m off, which can't see it back.
        int seer = -1;
        float least = float.MaxValue;
        for (int t = 0; t < Data.Units.Length; t++)
            if (Data.Units[t].Faction == W.Config.Seats[0].Faction && Data.Units[t].Sight < least && Data.Units[t].SpeedPerTick > 0) { least = Data.Units[t].Sight; seer = t; }
        int c = Spawn(1, Swinger, spot);
        int target = Spawn(0, seer, spot + new NVector2(16f, 0f));
        int watcher = Spawn(0, seer, spot + new NVector2(4f, 4f));
        Sim.Enqueue(Command.HoldPosition(0, Handle(target)));
        Sim.Enqueue(Command.Attack(1, Handle(c), Handle(target), false));
        float span = UnitViews.SwingReturnTicks(_attack.WindupTicks, _attack.CooldownTicks);
        int phase = 0, hiddenFrames = 0, reShownTick = -1;
        float reShownAngle = float.NaN, expected = float.NaN, away = 0f, longest = 0f;
        for (int f = 0; f < 60 * 20 && phase < 3; f++)
        {
            Frame();
            if (U.Alive[target]) U.Hp[target] = W.MaxHp(target); // kept alive: the row is about sight, not the kill
            int since = _attack.CooldownTicks - _attack.WindupTicks - U.CooldownTicks[c];
            bool released = U.WindupTicks[c] == 0 && U.CooldownTicks[c] > 0 && since >= 0;
            if (phase == 0 && released && since >= 4)
            {
                // Mid-return: the watcher walks off (written: the row is about the view, not the walk).
                Place(watcher, spot + new NVector2(60f, 4f), 0f);
                phase = 1;
            }
            else if (phase == 1)
            {
                if (!Units.IsShown(c)) hiddenFrames++;
                if (hiddenFrames > 0 && since >= span / 2)
                {
                    Place(watcher, spot + new NVector2(4f, 4f), 0f);
                    phase = 2;
                }
            }
            else if (phase == 2 && Units.IsShown(c))
            {
                reShownTick = W.TickNumber;
                reShownAngle = Angle(c);
                expected = Units.Models!.SwingDegrees(Swinger) * UnitViews.SwingShare(W, c, (float)Runner.Alpha, out _);
                phase = 3;
            }
            if (Units.IsShown(c))
            {
                away = MathF.Abs(Angle(c)) > 0f ? away + (float)FrameSeconds : 0f;
                longest = Math.Max(longest, away);
            }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(6) an enemy Catapult out of sight mid-return for {hiddenFrames} frames, back in sight at tick {reShownTick}: drawn at {reShownAngle:F2} deg, the swing's place {expected:F2}; away from rest at most {longest:F2} s at a stretch while seen"));
        Check(phase == 3 && hiddenFrames > 0 && MathF.Abs(reShownAngle - expected) < 1e-3f && longest <= _attack.CooldownTicks / (float)SimConstants.TicksPerSecond,
            $"(6) sight: phase {phase}, hidden {hiddenFrames} frames, drawn {reShownAngle} vs {expected}, {longest} s away");
        await Frames(1);
    }

    // ---- (M) criterion 8 ----

    private async Task AllocationRows()
    {
        // 40 Catapults in a ring 13 m out from a centre, each throwing at its own held dummy 10 m further out (kept alive: a
        // building fell to the first volley), so all 40 keep firing.
        NVector2 centre = FarSpot(40f, 12);
        var ring = new List<int>();
        var dummies = new List<int>();
        for (int k = 0; k < 40; k++)
        {
            float a = k * MathF.Tau / 40f;
            var dir = new NVector2(MathF.Cos(a), MathF.Sin(a));
            int c = Spawn(0, Swinger, centre + dir * 13f);
            int d = Dummy(centre + dir * 23f);
            ring.Add(c);
            dummies.Add(d);
            Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        }
        for (int f = 0; f < 120; f++)
        {
            Frame();
            foreach (int d in dummies) KeepAlive(d);
        }
        int swinging = 0;
        foreach (int i in ring) if (Units.ShownSwing(i) > 0f) swinging++;
        long bytes = 0;
        int shots = 0;
        // A whole shot cycle and more (6 s): windups, releases, stones in the air, landings, returns.
        for (int f = 0; f < 360; f++)
        {
            Runner.FixedFrameDelta = FrameSeconds;
            Runner._Process(FrameSeconds);
            long start = GC.GetAllocatedBytesForCurrentThread();
            Units._Process(FrameSeconds);
            Combat._Process(FrameSeconds);
            Shots._Process(FrameSeconds);
            bytes += GC.GetAllocatedBytesForCurrentThread() - start;
            shots = Math.Max(shots, Shots.ShownLobs);
            foreach (int d in dummies) KeepAlive(d);
        }
        GD.Print($"(M) 40 Catapults firing ({ring.Count} placed, {swinging} mid-swing after 2 s, up to {shots} stones drawn in one frame): 360 frames of the three views allocated {bytes} bytes");
        Check(ring.Count == 40 && shots > 0 && bytes == 0, $"(M) {ring.Count} Catapults, {shots} stones, {bytes} bytes over 360 frames");

        // 40 machine deaths in one tick through the views' death hook (the event array made beforehand).
        var deaths = new DeathEvent[ring.Count];
        for (int k = 0; k < ring.Count; k++)
        {
            int i = ring[k];
            deaths[k] = new DeathEvent(Handle(i), false, Swinger, 0, 1, U.Position[i]);
        }
        foreach (int i in ring) U.Free(Handle(i));
        long dStart = GC.GetAllocatedBytesForCurrentThread();
        Combat.AddDeaths(W, deaths, W.TickNumber);
        Units.Sync(W, 0.5f, (float)FrameSeconds);
        Combat.Sync(W, 0.5f);
        long dBytes = GC.GetAllocatedBytesForCurrentThread() - dStart;
        GD.Print($"(M) 40 Catapult deaths in one tick: {Combat.WrecksShown} wrecks; the death hook and the next frame allocated {dBytes} bytes");
        Check(dBytes == 0 && Combat.WrecksShown >= 40, $"(M) 40 deaths: {dBytes} bytes, {Combat.WrecksShown} wrecks");
        await Frames(1);
    }
}
