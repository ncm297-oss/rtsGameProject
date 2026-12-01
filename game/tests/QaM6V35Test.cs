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
using Rts.Sim.Map;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// QA for M6-V35 (the Catapult's arm, the stone's start, the machines' wrecks): attacks beyond the developer's own scenes.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM6V35Test.tscn</c>; prints
/// "QA M6-V35 TEST PASS" or FAIL lines; rows for open bugs print "QA M6-V35 TEST KNOWN BUG-nnnn" and fail only with
/// <c>-- --strict</c>. Rows:
/// <list type="bullet">
/// <item>(V) one Catapult, game speed changed every 37 frames through 0.5, 1, 2, 4 while it fires 6 shots (real runner frames
/// at 60 a second): every frame of a release tick has the arm within 3 degrees of the beam, never beyond either end, no NaN.</item>
/// <item>(G) 40 Catapults with staggered first attacks (one a tick) and the same speed changes: every release-tick frame of
/// every machine at the beam (within 3 degrees), every windup frame at the pose the sim's swing gives, never beyond either end.</item>
/// <item>(Q) retarget mid-windup (a new Attack order on another dummy): the arm at rest within a windup, not away longer
/// than a cooldown, and the next real release at the beam.</item>
/// <item>(J) a teleport on test data mid-windup (the machine and its dummy moved 30 m): the shot's first drawn point within
/// 0.15 m of the bucket at the release.</item>
/// <item>(N) a windup that ends with no shot (its target inside the minimum range, or past range and grace, on the release
/// tick): the stone in the bucket is not hidden and the arm does not throw (BUG-1984). M6-V36 fixed the bug and restated the
/// row's bound to that brief's criterion 1, a plain check now: the stone hidden on no frame, the arm (forward on the release
/// tick) back at rest within 10 ticks and at rest after, no more than 15 degrees between two of three frames a tick.</item>
/// <item>(B) a swing given up (Stop mid-windup), saved a windup's time later and loaded into a fresh view: drawn as live
/// (BUG-1983; a plain check since M6-VH12, which reads the sim's saved <c>LastSwing</c>).</item>
/// <item>(W) wrecks: a reused unit slot (the wreck stays where it was, the new machine at rest); an enemy machine dying in
/// explored fog held back exactly as a soldier's disc beside it; 70 machine deaths past the pool through the real death
/// hook allocate nothing; the wrecks of a match saved and loaded (what the load shows is printed).</item>
/// </list>
/// </remarks>
public partial class QaM6V35Test : MachineSceneBase
{
    private const string Tag = "QA M6-V35 TEST";
    private const double FrameSeconds = 1.0 / 60.0;
    private static readonly double[] Speeds = { 0.5, 1.0, 2.0, 4.0, 1.0, 0.5, 2.0 };
    private bool _strict;
    private float _stop;
    private AttackDef _attack = null!;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        _strict = Array.IndexOf(OS.GetCmdlineUserArgs(), "--strict") >= 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            if (Check(Swinger >= 0 && Still >= 0, "want a machine with a swing and one without"))
            {
                _attack = Data.Units[Swinger].Attack;
                StartMatch(fog: false, drive: true);
                _stop = Units.Models!.SwingDegrees(Swinger);
                SpeedRow();
                StaggerRow();
                RetargetRow();
                await EndMatch();
                StartMatch(fog: false);
                TeleportRow();
                NoShotRows();
                GivenUpLoadRow();
                ReusedSlotRow();
                PoolAllocationRow();
                await SaveLoadRow();
                await EndMatch();
                StartMatch(fog: true);
                ExploredFogRow();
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

    private void Frame()
    {
        Runner.FixedFrameDelta = FrameSeconds;
        Runner._Process(FrameSeconds);
        Units._Process(FrameSeconds);
        Combat._Process(FrameSeconds);
        Shots._Process(FrameSeconds);
    }

    private int Dummy(NVector2 at)
    {
        int d = Spawn(1, Still, at);
        Sim.Enqueue(Command.HoldPosition(1, Handle(d)));
        return d;
    }

    private void KeepAlive(int d)
    {
        if (d >= 0 && U.Alive[d]) U.Hp[d] = W.MaxHp(d);
    }

    // The projectile `attacker` fired on the last tick (still at its launch point), or -1.
    private int NewShot(EntityHandle attacker)
    {
        ProjectileStore p = W.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && ShotEnds.Of(p, k).Attacker == attacker && p.Position[k] == p.PrevPosition[k]) return k;
        return -1;
    }

    private int ShotsInAir(EntityHandle attacker)
    {
        int n = 0;
        ProjectileStore p = W.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && ShotEnds.Of(p, k).Attacker == attacker) n++;
        return n;
    }

    // A flat spot with no live unit or building within `far` m.
    private NVector2 FarSpot(float far, int reach)
    {
        for (int skip = 0; skip < 4000; skip += 7)
        {
            NVector2 p = FlatSpot(skip, reach);
            bool ok = true;
            for (int i = 0; i < U.Capacity && ok; i++)
                if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
            if (ok) return p;
        }
        return FlatSpot(0, reach);
    }

    private bool Beyond(float angle) => float.IsNaN(angle) || angle * MathF.Sign(_stop) < -1e-4f || MathF.Abs(angle) > MathF.Abs(_stop) + 1e-4f;

    // ---- (V) ----

    private void SpeedRow()
    {
        NVector2 spot = FarSpot(40f, 10);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        EntityHandle h = Handle(c);
        Sim.Enqueue(Command.Attack(0, h, Handle(d), false));
        int releases = 0, releaseFrames = 0, beyond = 0, f = 0;
        float worst = 0f;
        for (; f < 60 * 120 && releases < 6; f++)
        {
            Runner.GameSpeed = Speeds[(f / 37) % Speeds.Length];
            int before = W.TickNumber;
            Frame();
            KeepAlive(d);
            float a = Units.ShownSwingDegrees(c);
            if (Beyond(a)) beyond++;
            if (W.TickNumber != before && NewShot(h) >= 0) releases++;
            if (NewShot(h) >= 0)
            {
                releaseFrames++;
                worst = Math.Max(worst, MathF.Abs(a - _stop));
            }
        }
        Runner.GameSpeed = 1.0;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(V) speed changed every 37 frames ({string.Join("/", Speeds)}): {releases} releases in {f} frames, {releaseFrames} release-tick frames at most {worst:F3} deg off the beam, {beyond} frames beyond an end or NaN"));
        Check(releases == 6 && releaseFrames >= 1 && worst <= 3f && beyond == 0, $"(V) {releases} releases, {releaseFrames} frames, worst {worst}, beyond {beyond}");
        Free(c);
        Free(d);
    }

    // ---- (G) ----

    private void StaggerRow()
    {
        NVector2 centre = FarSpot(45f, 12);
        var ring = new List<int>();
        var dummies = new List<int>();
        for (int k = 0; k < 40; k++)
        {
            float ang = k * MathF.Tau / 40f;
            var dir = new NVector2(MathF.Cos(ang), MathF.Sin(ang));
            ring.Add(Spawn(0, Swinger, centre + dir * 13f));
            dummies.Add(Dummy(centre + dir * 24f));
        }
        var ordered = new bool[40];
        var releases = new int[40];
        int releaseFrames = 0, beyond = 0, poseOff = 0, frames = 0;
        float worstRelease = 0f, worstPose = 0f;
        for (int f = 0; f < 60 * 30; f++)
        {
            Runner.GameSpeed = Speeds[(f / 37) % Speeds.Length];
            int before = W.TickNumber;
            Frame();
            frames++;
            foreach (int d in dummies) KeepAlive(d);
            // One more machine ordered each tick: their cycles fall out of step.
            if (W.TickNumber != before)
                for (int k = 0; k < 40; k++)
                    if (!ordered[k]) { ordered[k] = true; Sim.Enqueue(Command.Attack(0, Handle(ring[k]), Handle(dummies[k]), false)); break; }
            for (int k = 0; k < 40; k++)
            {
                int c = ring[k];
                float a = Units.ShownSwingDegrees(c);
                if (Beyond(a)) beyond++;
                if (NewShot(Handle(c)) >= 0)
                {
                    if (W.TickNumber != before) releases[k]++;
                    releaseFrames++;
                    worstRelease = Math.Max(worstRelease, MathF.Abs(a - _stop));
                }
                if (U.WindupTicks[c] > 0)
                {
                    float want = _stop * UnitViews.SwingShare(W, c, (float)Runner.Alpha, out _);
                    float off = MathF.Abs(want - a);
                    worstPose = Math.Max(worstPose, off);
                    if (off > 0.01f) poseOff++;
                }
            }
        }
        Runner.GameSpeed = 1.0;
        int fewest = int.MaxValue;
        foreach (int r in releases) fewest = Math.Min(fewest, r);
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(G) 40 Catapults, staggered, speed changes: {frames} frames, every machine released at least {fewest} times; {releaseFrames} machine release-tick frames at most {worstRelease:F3} deg off the beam; windup frames off the sim's pose {poseOff} (worst {worstPose:F3} deg); {beyond} beyond an end or NaN"));
        Check(fewest >= 3 && worstRelease <= 3f && beyond == 0 && poseOff == 0, $"(G) fewest {fewest}, worst release {worstRelease}, beyond {beyond}, pose off {poseOff}");
        foreach (int c in ring) Free(c);
        foreach (int d in dummies) Free(d);
        for (int f = 0; f < 4; f++) Frame();
    }

    // ---- (Q) ----

    private void RetargetRow()
    {
        NVector2 spot = FarSpot(45f, 10);
        int c = Spawn(0, Swinger, spot);
        int d1 = Dummy(spot + new NVector2(-12f, 0f));
        int d2 = Dummy(spot + new NVector2(0f, 12f));
        EntityHandle h = Handle(c);
        Sim.Enqueue(Command.Attack(0, h, Handle(d1), false));
        int switched = -1, restAt = -1, nextRelease = -1;
        float away = 0f, longest = 0f, atRelease = float.NaN;
        for (int f = 0; f < 60 * 15 && nextRelease < 0; f++)
        {
            int before = W.TickNumber;
            Frame();
            KeepAlive(d1);
            KeepAlive(d2);
            if (switched < 0 && U.WindupTicks[c] == _attack.WindupTicks / 2)
            {
                switched = W.TickNumber;
                Sim.Enqueue(Command.Attack(0, h, Handle(d2), false));
            }
            float a = MathF.Abs(Units.ShownSwingDegrees(c));
            away = a > 0f ? away + (float)FrameSeconds : 0f;
            longest = Math.Max(longest, away);
            if (switched >= 0 && restAt < 0 && W.TickNumber > switched && a == 0f) restAt = W.TickNumber;
            if (switched >= 0 && W.TickNumber != before && W.TickNumber > switched + 1 && NewShot(h) >= 0) { nextRelease = W.TickNumber; atRelease = Units.ShownSwingDegrees(c); }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(Q) retargeted mid-windup at tick {switched}: at rest from tick {restAt}; away from rest at most {longest:F2} s at a stretch; next release at tick {nextRelease} at {atRelease:F2} deg (beam {_stop:F1})"));
        Check(switched >= 0 && restAt >= 0 && restAt - switched <= _attack.WindupTicks && longest <= _attack.CooldownTicks / 20f && nextRelease > 0 && MathF.Abs(atRelease - _stop) <= 3f,
            $"(Q) switched {switched}, rest {restAt}, longest {longest}, release {nextRelease} at {atRelease}");
        Free(c);
        Free(d1);
        Free(d2);
    }

    // ---- (J) ----

    private void TeleportRow()
    {
        NVector2 spot = FarSpot(45f, 10);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        EntityHandle h = Handle(c);
        Tick();
        Draw(1f, 0f);
        Vector3 bucket = TileCentreInSwing(c, "bucket");
        Sim.Enqueue(Command.Attack(0, h, Handle(d), false));
        NVector2 jump = new(0f, 30f);
        bool moved = false;
        float gap = float.NaN;
        for (int t = 0; t < 40 && float.IsNaN(gap); t++)
        {
            if (!moved && U.WindupTicks[c] > 0 && U.WindupTicks[c] <= _attack.WindupTicks / 2)
            {
                moved = true;
                U.Position[c] += jump; U.PrevPosition[c] = U.Position[c];
                U.Position[d] += jump; U.PrevPosition[d] = U.Position[d];
            }
            Tick();
            KeepAlive(d);
            int shot = NewShot(h);
            Units.Sync(W, 0f, 1f / 60f);
            Shots.Sync(W, 0f);
            if (shot < 0) continue;
            Vector3 b = Units.SwingNodeOf(c)!.GlobalTransform * bucket;
            for (int k = 0; k < Shots.Shown; k++)
                if (Shots.DrawnSlot(k) == shot) gap = Shots.DrawnAt(k).DistanceTo(b);
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(J) moved 30 m mid-windup {moved}: the shot's first drawn point {gap:F3} m from the bucket's drawn centre"));
        Check(moved && gap <= 0.15f, $"(J) moved {moved}, gap {gap}");
        Free(c);
        Free(d);
    }

    // ---- (N) ----

    private void NoShotRows()
    {
        foreach ((string label, float to) in new[] { ("inside the minimum range", 3f), ("past range and grace", _attack.Range + 4f) })
        {
            NVector2 spot = FarSpot(50f, 10);
            int c = Spawn(0, Swinger, spot);
            int d = Dummy(spot + new NVector2(-12f, 0f));
            EntityHandle h = Handle(c);
            Sim.Enqueue(Command.Attack(0, h, Handle(d), false));
            bool moved = false;
            int end = -1, shots = 0, hiddenFrames = 0, armFrames = 0, lastAway = -1;
            float worst = 0f, worstStep = 0f, prev = float.NaN;
            for (int t = 0; t < 60; t++)
            {
                if (!moved && U.WindupTicks[c] == 1)
                {
                    // On the windup's last tick the target is where no shot can go.
                    moved = true;
                    NVector2 p = spot + new NVector2(-to, 0f);
                    U.Position[d] = U.PrevPosition[d] = p;
                }
                if (moved) { U.Position[d] = U.PrevPosition[d] = spot + new NVector2(-to, 0f); }
                Tick();
                KeepAlive(d);
                if (moved && end < 0) end = W.TickNumber;
                if (!moved) { Draw(0.5f, 1f / 60f); continue; }
                shots += ShotsInAir(h);
                // M6-V36 (criterion 1's bound, rule 88): three frames a tick (60 frames a second at game speed 1), the turn
                // between two frames measured while the arm moves.
                for (int k = 0; k < 3; k++)
                {
                    Draw(k / 3f, 1f / 60f);
                    float a = Units.ShownSwingDegrees(c);
                    if (!float.IsNaN(prev) && (a != 0f || prev != 0f)) worstStep = Math.Max(worstStep, MathF.Abs(a - prev));
                    prev = a;
                    if (W.TickNumber >= end)
                    {
                        if (Units.ShotHidden(c)) hiddenFrames++;
                        if (Units.ShownSwing(c) > 0f) { armFrames++; lastAway = W.TickNumber; worst = Math.Max(worst, MathF.Abs(a)); }
                    }
                }
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(N) target {label} on the release tick (tick {end}): shots in the air {shots}; over the next ~58 ticks (3 frames a tick) the stone in the bucket hidden on {hiddenFrames} frames, the arm away from rest on {armFrames} frames (up to {worst:F1} deg), last away at tick {lastAway} ({lastAway - end} ticks after the release); the largest turn between two frames {worstStep:F2} deg"));
            Check(moved, $"(N) {label}: never reached the windup's last tick");
            // M6-V36 restates the row to the brief's criterion 1 (BUG-1984, fixed there, so a plain check now): no shot, the stone
            // never hidden, the arm back at rest within 10 ticks of the release tick and at rest after, no more than 15 degrees
            // between two frames on its way.
            Check(shots == 0 && hiddenFrames == 0 && lastAway - end < 10 && worstStep <= 15f, $"(N) {label} (BUG-1984): shots {shots}, the stone hidden on {hiddenFrames} frames, the arm away until {lastAway - end} ticks after the release, {worstStep:F2} deg between two frames");
            Free(c);
            Free(d);
        }
    }

    // ---- (B) BUG-1983: a swing given up, saved after a windup's time and loaded ----

    private void GivenUpLoadRow()
    {
        NVector2 spot = FarSpot(50f, 10);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        EntityHandle h = Handle(c);
        Sim.Enqueue(Command.Attack(0, h, Handle(d), false));
        int given = -1;
        for (int t = 0; t < 60 && given < 0; t++)
        {
            Tick();
            KeepAlive(d);
            Draw(0.5f, 1f / 60f);
            if (U.WindupTicks[c] == _attack.WindupTicks / 2) { given = W.TickNumber; Sim.Enqueue(Command.Stop(0, h)); }
        }
        for (int t = 0; t < _attack.WindupTicks + 4; t++) { Tick(); KeepAlive(d); Draw(0.5f, 1f / 60f); }
        float live = Units.ShownSwingDegrees(c);
        using var stream = new MemoryStream();
        Simulation? loaded = Sim.TrySave(stream, out _) && (stream.Position = 0) == 0 && Simulation.TryLoad(Data, stream, out Simulation? l, out _) ? l : null;
        float after = float.NaN;
        if (loaded != null)
        {
            var fresh = new UnitViews();
            AddChild(fresh);
            fresh.Bind(Data, loaded.World.Units.Capacity, MatchNode.PlayerRgb);
            fresh.Sync(loaded.World, 0.5f, 0f);
            after = fresh.ShownSwingDegrees(c);
            RemoveChild(fresh);
            fresh.QueueFree();
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(B) Stop mid-windup at tick {given}, saved {_attack.WindupTicks + 4} ticks later: live arm {live:F2} deg, the loaded view {after:F2} deg"));
        Check(given >= 0 && loaded != null, $"(B) given {given}, loaded {loaded != null}");
        // M6-VH12 (BUG-1983 fixed: the view reads the sim's saved LastSwing): was a KNOWN row.
        Check(MathF.Abs(after - live) <= 2f, $"(B) BUG-1983: after a load the given-up swing is drawn at {after:F2} deg against the live {live:F2}");
        Free(c);
        Free(d);
    }

    // ---- (W) ----

    private int MarkerAt(NVector2 p)
    {
        DeathMarkers m = Combat.Markers;
        int found = -1;
        for (int i = 0; i < m.Capacity; i++) if (m.Active[i] && m.Position[i] == p) found = i;
        return found;
    }

    private void ReusedSlotRow()
    {
        NVector2 spot = FarSpot(45f, 10);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        for (int t = 0; t < 60 && !(U.WindupTicks[c] == 0 && U.CooldownTicks[c] > 0 && U.CooldownTicks[c] < _attack.CooldownTicks - _attack.WindupTicks - 10); t++)
        {
            Tick();
            KeepAlive(d);
            Draw(0.5f, 1f / 60f);
        }
        float before = Units.ShownSwingDegrees(c);
        NVector2 at = U.Position[c];
        float facing = U.Facing[c];
        // Dies in combat-free fashion through the death hook (what the sim raises), mid-return.
        EntityHandle h = Handle(c);
        U.Free(h);
        Combat.AddDeaths(W, new[] { new DeathEvent(h, false, Swinger, 0, 1, at) }, W.TickNumber);
        Draw(0.5f, 1f / 60f);
        int m = MarkerAt(at);
        Transform3D wreck = m >= 0 ? Combat.MarkerTransform(m) : default;
        Place(d, spot + new NVector2(-80f, 0f), 0f); // out of reach: the next machine has no reason to swing
        int next = Spawn(0, Swinger, spot + new NVector2(0f, 6f));
        Draw(0.5f, 1f / 60f);
        bool same = next == c;
        bool wreckKept = m >= 0 && Combat.MarkerShown(m) == 3 && Combat.MarkerTransform(m) == wreck;
        bool rest = U.WindupTicks[next] == 0 && U.CooldownTicks[next] == 0 && Units.ShownSwingDegrees(next) == 0f && !Units.ShotHidden(next)
            && Units.ShotNodeOf(next) is Node3D stone && stone.Visible;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(W) a Catapult dying mid-return at {before:F1} deg (facing {facing:F2}): wreck in marker {m}; slot {c} reused by the next Catapult {same}: the wreck kept as drawn {wreckKept}, the new machine at rest with its stone {rest}"));
        Check(Math.Abs(before) > 1f && same && wreckKept && rest, $"(W) reused slot: before {before}, same {same}, wreck kept {wreckKept}, rest {rest}");
        Free(next);
        Free(d);
    }

    private void PoolAllocationRow()
    {
        Tick();
        Draw(0.5f, 0f);
        NVector2 spot = FarSpot(30f, 10);
        int baseWrecks = Combat.WrecksShown;
        var deaths = new DeathEvent[70];
        for (int k = 0; k < 70; k++)
            deaths[k] = new DeathEvent(new EntityHandle(0, 1), false, Swinger, 0, 1, spot + new NVector2((k % 10) * 2.3f - 11f, (k / 10) * 2.7f - 9f + 0.17f));
        // Warm: the same storm once, expired, so every code path ran before the measure.
        Combat.AddDeaths(W, deaths, W.TickNumber);
        int end = W.TickNumber + DeathMarkers.UnitLifetimeTicks + 1;
        while (W.TickNumber < end) Tick();
        Draw(0.5f, 0f);
        long start = GC.GetAllocatedBytesForCurrentThread();
        Combat.AddDeaths(W, deaths, W.TickNumber);
        Draw(0.5f, 1f / 60f);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        int cat = Combat.WrecksShownOf(Swinger), discs = 0;
        for (int i = 0; i < Combat.Markers.Capacity; i++) if (Combat.MarkerShown(i) == 1) discs++;
        GD.Print($"(W) 70 Catapult deaths in one tick, past the pool (after {baseWrecks} wrecks): Catapult wrecks {cat} of {CombatViews.WreckCapacity}, discs {discs}; the hook and the next frame allocated {bytes} bytes");
        Check(bytes == 0 && cat == CombatViews.WreckCapacity && discs == 70 - CombatViews.WreckCapacity, $"(W) pool: {bytes} bytes, {cat} wrecks, {discs} discs");
        end = W.TickNumber + DeathMarkers.UnitLifetimeTicks + 1;
        while (W.TickNumber < end) Tick();
        Draw(0.5f, 0f);
        Check(Combat.WrecksShown == 0, $"(W) {Combat.WrecksShown} wrecks left after their time");
    }

    private async Task SaveLoadRow()
    {
        NVector2 spot = FarSpot(30f, 10);
        int c = Spawn(0, Swinger, spot);
        int killer = -1;
        for (int t = 0; t < Data.Units.Length && killer < 0; t++)
            if (Array.IndexOf(Rigid, t) < 0 && Data.Units[t].Faction == W.Config.Seats[1].Faction && Data.Units[t].Attack.Value > 0 && Data.Units[t].Attack.ProjectileTypeId < 0) killer = t;
        U.Hp[c] = 1;
        int k = Spawn(1, killer, spot + new NVector2(0f, 1.9f));
        Sim.Enqueue(Command.Attack(1, Handle(k), Handle(c), false));
        for (int t = 0; t < 200 && U.Alive[c]; t++) { Tick(); Draw(0.5f, 0f); }
        Tick();
        Draw(0.5f, 0f);
        int wrecksLive = Combat.WrecksShown;
        using var stream = new MemoryStream();
        bool saved = Sim.TrySave(stream, out _);
        stream.Position = 0;
        Simulation? loaded = saved && Simulation.TryLoad(Data, stream, out Simulation? l, out _) ? l : null;
        int wrecksLoaded = -1, discsLoaded = -1;
        if (loaded != null)
        {
            var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
            AddChild(other);
            other.StartLoaded(Data, loaded, LaunchOptions.Parse(new[] { "--mute", "--no-fog" }), "qa-m6v35.sav");
            other.GetNode<SimRunner>("SimRunner").ProcessMode = ProcessModeEnum.Disabled;
            var combat = other.GetNode<CombatViews>("World3D/CombatViews");
            combat.Sync(loaded.World, 0.5f);
            wrecksLoaded = combat.WrecksShown;
            discsLoaded = 0;
            for (int i = 0; i < combat.Markers.Capacity; i++) if (combat.MarkerShown(i) == 1) discsLoaded++;
            RemoveChild(other);
            other.QueueFree();
            await Frames(1);
        }
        GD.Print($"(W) a match saved with {wrecksLive} wreck(s) on the ground and loaded: {wrecksLoaded} wreck(s), {discsLoaded} disc(s) (the save keeps no markers today)");
        Check(loaded != null && wrecksLive >= 1 && wrecksLoaded >= 0, $"(W) save/load: loaded {loaded != null}, live wrecks {wrecksLive}");
        Free(k);
    }

    private void ExploredFogRow()
    {
        NVector2 spot = FlatSpot(reach: 8);
        int soldier = -1;
        for (int t = 0; t < Data.Units.Length && soldier < 0; t++)
            if (Array.IndexOf(Rigid, t) < 0 && Data.Units[t].Faction == W.Config.Seats[1].Faction) soldier = t;
        // Player 0 looks at the spot, then walks away: explored, not visible.
        int seer = Spawn(0, Still, spot + new NVector2(4f, 0f));
        for (int t = 0; t < 6; t++) { Tick(); Draw(0.5f, 0f); }
        Place(seer, spot + new NVector2(70f, 0f), 0f);
        for (int t = 0; t < 8; t++) { Tick(); Draw(0.5f, 0f); }
        W.NavGrid.WorldToCell(spot, out int sx, out int sy);
        int cell = sy * W.NavGrid.Width + sx;
        bool explored = W.Fog.IsExplored(0, cell) && !W.Fog.IsVisible(0, cell);
        int c = Spawn(1, Swinger, spot);
        int s = Spawn(1, soldier, spot + new NVector2(3f, 0f));
        NVector2 cAt = U.Position[c], sAt = U.Position[s];
        EntityHandle hc = Handle(c), hs = Handle(s);
        U.Free(hc);
        U.Free(hs);
        Combat.AddDeaths(W, new[] { new DeathEvent(hc, false, Swinger, 1, 0, cAt), new DeathEvent(hs, false, soldier, 1, 0, sAt) }, W.TickNumber);
        Draw(0.5f, 0f);
        int mc = MarkerAt(cAt), ms = MarkerAt(sAt);
        bool sameRule = mc >= 0 && ms >= 0 && Combat.MarkerPending(mc) == Combat.MarkerPending(ms) && (Combat.MarkerShown(mc) == 0) == (Combat.MarkerShown(ms) == 0);
        bool noWreck = Combat.WreckIndex(mc) < 0 == Combat.MarkerPending(mc);
        GD.Print($"(W) an enemy Catapult and soldier dying in explored fog (explored {explored}): Catapult pending {Combat.MarkerPending(mc)} shown {Combat.MarkerShown(mc)}, soldier pending {Combat.MarkerPending(ms)} shown {Combat.MarkerShown(ms)}; same rule {sameRule}; wrecks drawn {Combat.WrecksShown}");
        Check(explored && sameRule && noWreck, $"(W) explored fog: explored {explored}, same rule {sameRule}, no wreck while held {noWreck}");
    }

    private void Known(bool ok, string bug, string message)
    {
        if (ok)
        {
            GD.Print($"{Tag} KNOWN {bug} row now passes: {message}");
            return;
        }
        GD.Print($"{Tag} KNOWN {bug} (open): {message}");
        if (_strict) Failures.Add($"{bug}: {message}");
    }
}
