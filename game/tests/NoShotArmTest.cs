using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Replays;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V36 criteria 1, 2 and 4 (BUG-1984): a Catapult whose windup runs out with no shot keeps its stone and eases its arm back to
/// rest, through the real runner (its every tick read by the views' tick hooks) at the game speeds and frame rates players use.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/NoShotArmTest.tscn</c>; prints "NO SHOT
/// ARM TEST PASS" or FAIL lines; a row for an open bug prints "NO SHOT ARM TEST KNOWN BUG-nnnn" and fails only with
/// <c>-- --strict</c>. The no-shot is made by moving the held dummy target, from a tick hook after the windup's second-last
/// tick, inside the minimum range ("too near") or past range and grace ("too far"). Rows:
/// <list type="bullet">
/// <item>(S) both cases at game speeds 1, 2 and 4 and 30, 60 and 144 frames a second, and with a frame 0.3 s long (six ticks a
/// frame): no shot; the stone hidden on no frame; the arm back at rest within 10 ticks of the release tick and at rest to the
/// cooldown's end; at speed 1 and 60 frames a second no more than 15 degrees between two frames while it moves.</item>
/// <item>(A) the attacker is matched: two Catapults release on one tick, one with a shot and one without; the one that fired
/// throws (stone hidden, arm returning over the cooldown), the other eases back with its stone.</item>
/// <item>(H) 20 swordsmen rushing three Catapults, recorded (commands only): every release the view noted with no shot keeps
/// its stone and is at rest within 10 ticks; then (R) the recording played back: the same arm angle and stone at every tick.</item>
/// <item>(L) after a load inside a no-shot cooldown (3 and 20 ticks after the release): what a fresh view draws, against the
/// live view: the same arm and stone (M6-VH12, BUG-1983: the view reads the sim's saved <c>LastSwing</c>; was a known row).</item>
/// <item>(T) the Sapper's throw (a type whose attack clip is one-shot): after a windup with no shot, its clip never plays the
/// throw's follow-through, in either case.</item>
/// <item>(P) the real engine frames, the tree paused while the arm eases back: the angle and the tick stand still for 30 frames.</item>
/// <item>(K) M8-V1 (BUG-1988): in a second match, a tower in building slot 1 and a Catapult in unit slot 1 (both generation 1: the
/// handles alias) and the tower's shot on the Catapult's empty release tick: the Catapult is noted NoShot, its stone never
/// hidden and its arm at rest within 10 ticks. The shot helpers count a unit's shots only (a building's handle is not a unit's).</item>
/// </list>
/// </remarks>
public partial class NoShotArmTest : MachineSceneBase
{
    private const string Tag = "NO SHOT ARM TEST";
    private bool _strict;
    private AttackDef _attack = null!;
    // The forced case the tick hook drives: the machine, its dummy, where the dummy goes, and the release tick (-1: not yet).
    private int _forceSlot = -1, _forceDummy = -1, _releaseTick = -1;
    private NVector2 _forceTo;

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
                StartMatch(fog: false, record: true, drive: true);
                Runner.Ticked += OnTick;
                List<(int Tick, int Slot, float Angle, bool Hidden)> live = RushRow();
                Replay replay = Runner.Recorder!.ToReplay();
                int firstWrite = W.TickNumber;
                await ReplayRow(replay, live, firstWrite);
                SpeedRows();
                AttackerRow();
                LoadRows();
                SapperRow();
                await PauseRow();
                Runner.Ticked -= OnTick;
                await EndMatch();
                // (K) needs fresh stores (both slot 1s at generation 1), so it has a match of its own (unrecorded: it writes positions).
                StartMatch(fog: false, drive: true);
                Runner.Ticked += OnTick;
                AliasRow();
                Runner.Ticked -= OnTick;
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

    private void Frame(double dt)
    {
        Runner.FixedFrameDelta = dt;
        Runner._Process(dt);
        Units._Process(dt);
        Combat._Process(dt);
        Shots._Process(dt);
    }

    // After every tick the runner runs (the views' hooks ran first): on the windup's second-last tick the dummy goes where no
    // shot can reach it, so the next tick (the release tick) fires nothing.
    private void OnTick(Simulation sim)
    {
        foreach (int k in _keepAlive)
            if (U.Alive[k]) U.Hp[k] = Data.Units[U.TypeId[k]].Hp;
        if (_bait >= 0 && U.Alive[_bait])
        {
            if (W.TickNumber == _baitAt) U.Position[_bait] = U.PrevPosition[_bait] = _baitIn;
            if (W.TickNumber == _baitOutAt) U.Position[_bait] = U.PrevPosition[_bait] = _baitOut;
        }
        if (_forceSlot < 0 || !U.Alive[_forceSlot] || _forceDummy < 0 || !U.Alive[_forceDummy]) return;
        if (_releaseTick < 0 && U.WindupTicks[_forceSlot] == 1)
        {
            _releaseTick = W.TickNumber + 1;
            U.Position[_forceDummy] = U.PrevPosition[_forceDummy] = _forceTo;
        }
    }

    private int Dummy(NVector2 at)
    {
        int d = Spawn(1, Still, at);
        Sim.Enqueue(Command.HoldPosition(1, Handle(d)));
        return d;
    }

    // Units spawned on one tick (so no one of them sees an enemy before the others are there): their slots, in the given order.
    private int[] SpawnAll((int Player, int Type, NVector2 At)[] wanted)
    {
        var alive = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) alive[i] = U.Alive[i];
        foreach (var w in wanted) Sim.Enqueue(Command.SpawnUnit(w.Player, w.Type, w.At));
        Tick();
        Tick();
        var slots = new int[wanted.Length];
        var taken = new bool[U.Capacity];
        for (int k = 0; k < wanted.Length; k++)
        {
            slots[k] = -1;
            float best = float.MaxValue;
            for (int i = 0; i < U.Capacity; i++)
            {
                if (!U.Alive[i] || alive[i] || taken[i] || U.Owner[i] != wanted[k].Player || U.TypeId[i] != wanted[k].Type) continue;
                float dd = NVector2.DistanceSquared(U.Position[i], wanted[k].At);
                if (dd < best) (best, slots[k]) = (dd, i);
            }
            if (slots[k] >= 0) taken[slots[k]] = true;
        }
        return slots;
    }

    // A flat spot with no live unit within `far` m.
    private NVector2 FarSpot(float far, int reach)
    {
        for (int skip = 0; skip < 4000; skip += 7)
        {
            NVector2 p = FlatSpot(skip, reach);
            bool ok = true;
            for (int i = 0; i < U.Capacity && ok; i++)
                if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
            // (K) places buildings: keep clear of those too.
            for (int i = 0; i < W.Buildings.Capacity && ok; i++)
                if (W.Buildings.Alive[i]) ok = NVector2.Distance(W.NavGrid.CellCenter(W.Buildings.Cell[i] % W.NavGrid.Width, W.Buildings.Cell[i] / W.NavGrid.Width), p) > far;
            if (ok) return p;
        }
        return FlatSpot(0, reach);
    }

    // Shots unit `attacker` fired on the last tick (still at their launch point). BUG-1988: a building's shot whose handle
    // equals the unit's is not the unit's.
    private int NewShots(EntityHandle attacker)
    {
        int n = 0;
        ProjectileStore p = W.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && UnitViews.IsUnitsShot(ShotEnds.Of(p, k), attacker) && p.Position[k] == p.PrevPosition[k]) n++;
        return n;
    }

    private int ShotsInAir(EntityHandle attacker)
    {
        int n = 0;
        ProjectileStore p = W.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && UnitViews.IsUnitsShot(ShotEnds.Of(p, k), attacker)) n++;
        return n;
    }

    // New shots by any building on the last tick, and of those how many carry unit `slot`'s handle (BUG-1988's alias).
    private (int Building, int Aliasing) NewBuildingShots(int slot)
    {
        int building = 0, alias = 0;
        ProjectileStore p = W.Projectiles;
        EntityHandle self = Handle(slot);
        for (int k = 0; k < p.Capacity; k++)
        {
            if (!p.Alive[k] || p.Position[k] != p.PrevPosition[k]) continue;
            ShotEnds e = ShotEnds.Of(p, k);
            if (!e.AttackerIsBuilding) continue;
            building++;
            if (e.Attacker == self) alias++;
        }
        return (building, alias);
    }

    private int CooldownEnd => _releaseTick + _attack.CooldownTicks - _attack.WindupTicks;

    // ---- (S) ----

    private record struct CaseResult(bool Forced, int Shots, int Hidden, int LastAway, float WorstStep, int Frames, UnitViews.SwingNote Note, string FirstHidden);

    // One forced no-shot: a Catapult at a held dummy 12 m off; the dummy moved `to` m off on the release tick. Frames of `dt`
    // seconds at game speed `speed`, measured from the release tick to the cooldown's end.
    private CaseResult RunCase(float to, double speed, double dt)
    {
        NVector2 spot = FarSpot(60f, 12);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        EntityHandle h = Handle(c);
        (_forceSlot, _forceDummy, _forceTo, _releaseTick) = (c, d, spot + new NVector2(-to, 0f), -1);
        Sim.Enqueue(Command.Attack(0, h, Handle(d), false));
        Runner.GameSpeed = speed;
        int shots = 0, hidden = 0, lastAway = -1, frames = 0;
        float worstStep = 0f, prev = float.NaN;
        var note = UnitViews.SwingNote.None;
        string firstHidden = "";
        for (int f = 0; f < 20000; f++)
        {
            Frame(dt);
            if (_releaseTick < 0 || W.TickNumber < _releaseTick) continue;
            if (W.TickNumber >= CooldownEnd) break;
            frames++;
            shots += ShotsInAir(h);
            if (note == UnitViews.SwingNote.None) note = Units.NoteOf(W, c);
            float a = Units.ShownSwingDegrees(c);
            if (!float.IsNaN(prev) && (a != 0f || prev != 0f)) worstStep = Math.Max(worstStep, MathF.Abs(a - prev));
            prev = a;
            if (Units.ShotHidden(c) && hidden++ == 0)
                firstHidden = string.Create(CultureInfo.InvariantCulture, $" (first hidden: {W.TickNumber - _releaseTick} ticks after the release, alpha {Runner.Alpha:F2}, windup {U.WindupTicks[c]}, cooldown {U.CooldownTicks[c]}, note {Units.NoteOf(W, c)}, state {U.State[c]})");
            if (Units.ShownSwing(c) > 0f) lastAway = W.TickNumber;
        }
        Runner.GameSpeed = 1.0;
        bool forced = _releaseTick >= 0;
        _forceSlot = _forceDummy = -1;
        Free(c);
        Free(d);
        return new CaseResult(forced, shots, hidden, forced && lastAway >= 0 ? lastAway - _releaseTick : -1, worstStep, frames, note, firstHidden);
    }

    private void SpeedRows()
    {
        var cases = new (string Label, float To)[] { ("too near", 3f), ("too far", _attack.Range + 4f) };
        foreach ((string label, float to) in cases)
        {
            foreach (double speed in new[] { 1.0, 2.0, 4.0 })
                foreach (double fps in new[] { 30.0, 60.0, 144.0 })
                    CheckCase(label, to, speed, 1.0 / fps, string.Create(CultureInfo.InvariantCulture, $"x{speed:0} {fps:0} fps"), speed == 1.0 && fps == 60.0);
            CheckCase(label, to, 1.0, 0.3, "x1, frames 0.3 s long (6 ticks)", false);
        }
    }

    private void CheckCase(string label, float to, double speed, double dt, string how, bool stepBound)
    {
        CaseResult r = RunCase(to, speed, dt);
        bool atRest = r.LastAway < 10;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(S) {label}, {how}: release tick {_releaseTick}, noted {r.Note}; shots {r.Shots}; {r.Frames} frames to the cooldown's end: stone hidden on {r.Hidden}{r.FirstHidden}, the arm last away {r.LastAway} ticks after the release, largest turn between two frames {r.WorstStep:F2} deg"));
        Check(r.Forced && r.Shots == 0 && r.Note == UnitViews.SwingNote.NoShot && r.Hidden == 0 && atRest && r.Frames > 0 && (!stepBound || r.WorstStep <= 15f),
            $"(S) {label}, {how}: forced {r.Forced}, shots {r.Shots}, note {r.Note}, hidden {r.Hidden}, last away {r.LastAway}, step {r.WorstStep}");
    }

    // ---- (A) ----

    private void AttackerRow()
    {
        // Two Catapults side by side, each with its own held dummy: they release on the same tick; the first one's dummy is moved
        // inside its minimum range on the windup's second-last tick, the other's is left. The dummies start out of sight (no
        // machine picks one up by itself: an idle unit's scan is staggered by slot), then both are put 12 m off and both attacks
        // ordered on one tick, so both windups start on the next tick.
        NVector2 spot = FarSpot(80f, 12);
        int[] all = SpawnAll(new[] { (0, Swinger, spot), (0, Swinger, spot + new NVector2(0f, 8f)), (1, Still, spot + new NVector2(-40f, 0f)), (1, Still, spot + new NVector2(-40f, 8f)) });
        int c1 = all[0], c2 = all[1], d1 = all[2], d2 = all[3];
        Sim.Enqueue(Command.HoldPosition(1, Handle(d1)));
        Sim.Enqueue(Command.HoldPosition(1, Handle(d2)));
        for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
        U.Position[d1] = U.PrevPosition[d1] = U.Position[c1] + new NVector2(-12f, 0f);
        U.Position[d2] = U.PrevPosition[d2] = U.Position[c2] + new NVector2(-12f, 0f);
        Sim.Enqueue(Command.Attack(0, Handle(c1), Handle(d1), false));
        Sim.Enqueue(Command.Attack(0, Handle(c2), Handle(d2), false));
        (_forceSlot, _forceDummy, _forceTo, _releaseTick) = (c1, d1, U.Position[c1] + new NVector2(-3f, 0f), -1);
        int fired2 = -1, hidden1 = 0, hidden2 = 0, away1 = -1, start1 = -1, start2 = -1;
        float mid2 = float.NaN;
        for (int f = 0; f < 3000; f++)
        {
            int before = W.TickNumber;
            Frame(1.0 / 60.0);
            if (start1 < 0 && U.WindupTicks[c1] > 0) start1 = W.TickNumber;
            if (start2 < 0 && U.WindupTicks[c2] > 0) start2 = W.TickNumber;
            if (W.TickNumber != before && fired2 < 0 && NewShots(Handle(c2)) > 0) fired2 = W.TickNumber;
            if (_releaseTick < 0 || W.TickNumber < _releaseTick) continue;
            if (W.TickNumber >= CooldownEnd - 12) break;
            if (Units.ShotHidden(c1)) hidden1++;
            if (Units.ShotHidden(c2)) hidden2++;
            if (Units.ShownSwing(c1) > 0f) away1 = W.TickNumber - _releaseTick;
            if (W.TickNumber == _releaseTick + 20) mid2 = Units.ShownSwingDegrees(c2);
        }
        _forceSlot = _forceDummy = -1;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(A) two Catapults releasing on one tick ({_releaseTick}; windups from ticks {start1} / {start2}; the second fired on tick {fired2}): the one with no shot hid its stone on {hidden1} frames, arm last away {away1} ticks after; the one that fired hid its stone on {hidden2} frames, its arm 20 ticks after at {mid2:F1} deg"));
        Check(fired2 == _releaseTick && hidden1 == 0 && away1 < 10 && hidden2 > 0 && MathF.Abs(mid2) > 10f,
            $"(A) fired {fired2} vs release {_releaseTick}, hidden {hidden1} / {hidden2}, away {away1}, the firing arm {mid2}");
        foreach (int s in new[] { c1, c2, d1, d2 }) Free(s);
    }

    // ---- (H) and (R) ----

    // The melee unit of the second seat's faction with the most hit points that walks and strikes units (the "swordsman").
    private int Swordsman()
    {
        int faction = W.Config.Seats[1].Faction, best = -1;
        for (int t = 0; t < Data.Units.Length; t++)
        {
            UnitDef u = Data.Units[t];
            if (u.Faction != faction || u.IsWorker || Array.IndexOf(Rigid, t) >= 0 || u.SpeedPerTick <= 0 || u.Attack.Value <= 0 || u.Attack.ProjectileTypeId >= 0) continue;
            if (u.Attack.Targets == AttackTargets.Buildings) continue;
            if (best < 0 || u.Hp > Data.Units[best].Hp) best = t;
        }
        return best;
    }

    private List<(int Tick, int Slot, float Angle, bool Hidden)> RushRow()
    {
        var live = new List<(int Tick, int Slot, float Angle, bool Hidden)>();
        int sword = Swordsman();
        if (!Check(sword >= 0, "(H) no melee type for the second seat")) return live;
        NVector2 spot = FarSpot(60f, 14);
        // Three Catapults and twenty swordsmen in a loose wedge 8.4 to 30 m out, all on one tick: the near ones charge across
        // the minimum range during the first windups (centre to centre 8.4 m is about 7 m edge to edge).
        var wanted = new List<(int, int, NVector2)>();
        for (int k = 0; k < 3; k++) wanted.Add((0, Swinger, spot + new NVector2(0f, (k - 1) * 4f)));
        for (int k = 0; k < 20; k++) wanted.Add((1, sword, spot + new NVector2(-8.4f - (k / 4) * 5.5f, ((k % 4) - 1.5f) * 2.5f)));
        int[] slots = SpawnAll(wanted.ToArray());
        var cats = new List<int>(slots[..3]);
        var swords = new List<int>(slots[3..]);
        for (int k = 0; k < 3; k++) Sim.Enqueue(Command.Attack(0, Handle(cats[k]), Handle(swords[k]), false));
        foreach (int s in swords) Sim.Enqueue(Command.AttackMove(1, Handle(s), spot));
        var noShot = new List<(int Slot, int Release)>();
        var seen = new HashSet<(int, int)>();
        int releases = 0;
        for (int f = 0; f < 60 * 20; f++)
        {
            int before = W.TickNumber;
            Frame(1.0 / 60.0);
            if (W.TickNumber == before) continue;
            // The angle and stone at this tick, alpha 0.5 (the replay compares them), then the frame's own drawing again.
            Units.Sync(W, 0.5f, 0f);
            for (int k = 0; k < 3; k++)
            {
                int c = cats[k];
                if (!U.Alive[c]) continue;
                if (NewShots(Handle(c)) > 0) releases++;
                if (Units.NoteOf(W, c) == UnitViews.SwingNote.NoShot)
                {
                    int release = W.TickNumber - (_attack.CooldownTicks - _attack.WindupTicks - U.CooldownTicks[c]);
                    if (seen.Add((c, release))) noShot.Add((c, release));
                }
                live.Add((W.TickNumber, c, Units.ShownSwingDegrees(c), Units.ShotHidden(c)));
            }
            Units.Sync(W, (float)Runner.Alpha, 0f);
            bool allDead = true;
            foreach (int c in cats) allDead &= !U.Alive[c];
            if (allDead) break;
        }
        // Per no-shot release: the stone and the arm over the ticks after it (from the per-tick list).
        int hidden = 0, late = 0;
        foreach ((int slot, int release) in noShot)
            foreach (var row in live)
            {
                if (row.Slot != slot || row.Tick < release || row.Tick >= release + _attack.CooldownTicks - _attack.WindupTicks) continue;
                if (row.Hidden) hidden++;
                if (row.Tick >= release + 10 && row.Angle != 0f) late++;
            }
        GD.Print($"(H) 20 swordsmen rushing three Catapults: {releases} shots thrown, {noShot.Count} windups with no shot noted; over those cooldowns the stone hidden on {hidden} ticks, the arm away 10+ ticks after the release on {late} ticks; Catapults alive at the end {cats.FindAll(c => U.Alive[c]).Count}");
        Check(noShot.Count > 0 && hidden == 0 && late == 0, $"(H) {noShot.Count} no-shot windups, hidden {hidden}, late {late}");
        _rushCats = cats;
        _rushSwords = swords;
        return live;
    }

    private List<int> _rushCats = new(), _rushSwords = new();

    private async Task ReplayRow(Replay replay, List<(int Tick, int Slot, float Angle, bool Hidden)> live, int lastLive)
    {
        var byTick = new Dictionary<(int, int), (float, bool)>();
        foreach (var r in live) byTick[(r.Tick, r.Slot)] = (r.Angle, r.Hidden);
        var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(other);
        ReplayError refused = other.StartReplay(Data, replay, LaunchOptions.Parse(new[] { "--mute", "--no-fog" }), "no-shot-arm-test.rts-replay");
        if (!Check(refused == ReplayError.None, $"(R) the recording refused: {refused}")) { other.QueueFree(); return; }
        var runner = other.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        runner.FixedFrameDelta = 0.05;
        var views = other.GetNode<UnitViews>("World3D/UnitViews");
        World pw = runner.Simulation!.World;
        int compared = 0, differ = 0;
        string first = "";
        while (runner.PlaybackState == PlaybackState.Playing && pw.TickNumber < lastLive)
        {
            int before = pw.TickNumber;
            runner._Process(0.05);
            if (pw.TickNumber == before) continue;
            views.Sync(pw, 0.5f, 0f);
            foreach (int c in _rushCats)
            {
                if (!byTick.TryGetValue((pw.TickNumber, c), out var want)) continue;
                compared++;
                float a = views.ShownSwingDegrees(c);
                bool h = views.ShotHidden(c);
                if (a != want.Item1 || h != want.Item2)
                {
                    differ++;
                    if (first.Length == 0) first = string.Create(CultureInfo.InvariantCulture, $"tick {pw.TickNumber} slot {c}: live {want.Item1:F3} / {want.Item2}, replay {a:F3} / {h}");
                }
            }
        }
        GD.Print($"(R) the rush played back: {compared} machine ticks compared, {differ} differ {first}; playback {runner.PlaybackState} ({runner.PlaybackError}) at tick {pw.TickNumber}");
        Check(compared >= live.Count - 3 && compared > 0 && differ == 0, $"(R) {compared} of {live.Count} compared, {differ} differ: {first}");
        RemoveChild(other);
        other.QueueFree();
        await Frames(1);
        foreach (int s in _rushCats) Free(s);
        foreach (int s in _rushSwords) Free(s);
    }

    // ---- (L) ----

    private void LoadRows()
    {
        NVector2 spot = FarSpot(60f, 12);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        (_forceSlot, _forceDummy, _forceTo, _releaseTick) = (c, d, spot + new NVector2(-3f, 0f), -1);
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        foreach (int after in new[] { 3, 20 })
        {
            for (int f = 0; f < 3000 && (_releaseTick < 0 || W.TickNumber < _releaseTick + after); f++) Frame(1.0 / 60.0);
            Units.Sync(W, 0.5f, 0f);
            float live = Units.ShownSwingDegrees(c);
            bool liveHidden = Units.ShotHidden(c);
            using var stream = new MemoryStream();
            Simulation? loaded = Sim.TrySave(stream, out _) && (stream.Position = 0) == 0 && Simulation.TryLoad(Data, stream, out Simulation? l, out _) ? l : null;
            float drawn = float.NaN;
            bool drawnHidden = false;
            if (loaded != null)
            {
                var fresh = new UnitViews();
                AddChild(fresh);
                fresh.Bind(Data, loaded.World.Units.Capacity, MatchNode.PlayerRgb);
                fresh.Sync(loaded.World, 0.5f, 0f);
                drawn = fresh.ShownSwingDegrees(c);
                drawnHidden = fresh.ShotHidden(c);
                RemoveChild(fresh);
                fresh.QueueFree();
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(L) saved {after} ticks after a release with no shot (tick {W.TickNumber}) and loaded into a fresh view: live arm {live:F2} deg, stone hidden {liveHidden}; the loaded view draws the arm at {drawn:F2} deg, stone hidden {drawnHidden} (M6-VH12: from the sim's saved LastSwing)"));
            Check(loaded != null && _releaseTick >= 0, $"(L) {after}: loaded {loaded != null}, release {_releaseTick}");
            // M6-VH12 (BUG-1983 fixed: the view reads the sim's saved LastSwing): was a KNOWN row.
            Check(loaded != null && MathF.Abs(drawn - live) <= 2f && drawnHidden == liveHidden,
                string.Create(CultureInfo.InvariantCulture, $"(L) BUG-1983: {after} ticks after a no-shot release: the loaded view draws {drawn:F2} deg / stone hidden {drawnHidden}, live {live:F2} / {liveHidden}"));
        }
        _forceSlot = _forceDummy = -1;
        Free(c);
        Free(d);
    }

    // ---- (T) ----

    private void SapperRow()
    {
        int sapper = -1;
        for (int t = 0; t < Data.Units.Length && sapper < 0; t++)
            if (Units.Models?.OneShotRelease(t, UnitModels.Clip.Attack) > 0f && Data.Units[t].Attack.ProjectileTypeId >= 0) sapper = t;
        if (!Check(sapper >= 0, "(T) no type with a one-shot throw")) return;
        AttackDef attack = Data.Units[sapper].Attack;
        float near = attack.MinRange > 0.5f ? attack.MinRange / 2f : -1f;
        // Edge to edge: the range counts from the two bodies' rims, so "too far" is past range and grace plus both radii.
        foreach ((string label, float to) in new[] { ("too near", near), ("too far", attack.Range + 3f) })
        {
            if (to < 0f) { GD.Print($"(T) {Data.Units[sapper].Key}: {label}: no minimum range, not run"); continue; }
            NVector2 spot = FarSpot(60f, 12);
            int s = Spawn(0, sapper, spot);
            int d = Dummy(spot + new NVector2(-Math.Min(attack.Range - 0.5f, 6f), 0f));
            (_forceSlot, _forceDummy, _forceTo, _releaseTick) = (s, d, spot + new NVector2(-to, 0f), -1);
            Sim.Enqueue(Command.Attack(0, Handle(s), Handle(d), false));
            int frames = 0, follow = 0, attackFrames = 0, shots = 0;
            UnitViews.SwingNote note = UnitViews.SwingNote.None;
            int end = -1;
            for (int f = 0; f < 6000; f++)
            {
                Frame(1.0 / 60.0);
                if (_releaseTick < 0 || W.TickNumber < _releaseTick) continue;
                end = _releaseTick + attack.CooldownTicks - attack.WindupTicks;
                if (W.TickNumber >= end) break;
                frames++;
                shots += ShotsInAir(Handle(s));
                if (note == UnitViews.SwingNote.None) note = Units.NoteOf(W, s);
                if (Units.ShownClip(s) == (int)UnitModels.Clip.Attack) attackFrames++;
                (float length, float release) = Units.OneShotOf(s);
                float at = Units.OneShotTimeOf(s);
                // Past the release point in the clip while nothing was thrown: the follow-through of a throw that never happened.
                if (length > 0f && at > release * length + 1e-4f) follow++;
            }
            GD.Print($"(T) {Data.Units[sapper].Key}, {label}: release tick {_releaseTick}, noted {note}, shots {shots}; {frames} frames to the cooldown's end, the attack clip shown on {attackFrames}, its follow-through on {follow}");
            Check(_releaseTick >= 0 && shots == 0 && note == UnitViews.SwingNote.NoShot && follow == 0, $"(T) {label}: release {_releaseTick}, shots {shots}, note {note}, follow-through frames {follow}");
            _forceSlot = _forceDummy = -1;
            Free(s);
            Free(d);
        }
    }

    // ---- (P) ----

    private async Task PauseRow()
    {
        NVector2 spot = FarSpot(60f, 12);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(spot + new NVector2(-12f, 0f));
        (_forceSlot, _forceDummy, _forceTo, _releaseTick) = (c, d, spot + new NVector2(-3f, 0f), -1);
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        ProcessMode = ProcessModeEnum.Always;
        MatchNode.ProcessMode = ProcessModeEnum.Pausable;
        Runner.FixedFrameDelta = 1.0 / 60.0;
        Runner.ProcessMode = ProcessModeEnum.Inherit;
        bool paused = false, still = true;
        float angle = 0f;
        int tick = 0;
        for (int f = 0; f < 60 * 20 && !paused; f++)
        {
            await Frames(1);
            float share = Units.ShownSwing(c);
            if (Units.NoteOf(W, c) == UnitViews.SwingNote.NoShot && share > 0.05f && share < 0.95f)
            {
                GetTree().Paused = true;
                paused = true;
                angle = Units.ShownSwingDegrees(c);
                tick = W.TickNumber;
            }
        }
        for (int f = 0; f < 30 && paused; f++)
        {
            await Frames(1);
            still &= Units.ShownSwingDegrees(c) == angle && W.TickNumber == tick && !Units.ShotHidden(c);
        }
        GetTree().Paused = false;
        Runner.ProcessMode = ProcessModeEnum.Disabled;
        MatchNode.ProcessMode = ProcessModeEnum.Inherit;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(P) paused while the arm eased back from a no-shot release at {angle:F2} deg (tick {tick}): still for 30 frames {still}"));
        Check(paused && still, $"(P) paused {paused}, still {still}");
        _forceSlot = _forceDummy = -1;
        Free(c);
        Free(d);
    }

    // ---- (K) ----

    // Units kept alive by topping their hit points up after every tick, and the bait the tower shoots (put in its range on
    // `_baitAt`, out on `_baitOutAt`): (K)'s scaffolding, as QaM6V36Test's (T).
    private readonly List<int> _keepAlive = new();
    private int _bait = -1, _baitAt = -1, _baitOutAt = -1;
    private NVector2 _baitIn, _baitOut;

    // The second player's first building type `want` accepts, placed round `centre`: its building slot (-1: none placed).
    private int FirstBuilding(int player, NVector2 centre, Func<BuildingDef, bool> want)
    {
        int faction = W.Config.Seats[player].Faction;
        for (int b = 0; b < Data.Buildings.Length; b++)
        {
            BuildingDef def = Data.Buildings[b];
            if (def.Faction != faction || !want(def)) continue;
            var anchor = centre - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
            var before = new bool[W.Buildings.Capacity];
            for (int i = 0; i < before.Length; i++) before[i] = W.Buildings.Alive[i];
            Sim.Enqueue(Command.SpawnBuilding(player, b, anchor));
            Tick();
            Tick();
            for (int i = 0; i < W.Buildings.Capacity; i++)
                if (W.Buildings.Alive[i] && !before[i]) return i;
        }
        return -1;
    }

    private void AliasRow()
    {
        // The second player keeps a unit (unit slot 0) so it is never defeated, and a first building (building slot 0), so the
        // tower takes building slot 1 as the Catapult takes unit slot 1, both at generation 1.
        int keeper = Dummy(FarSpot(80f, 6));
        int filler = FirstBuilding(1, FarSpot(60f, 10), d => d.Hp > 0 && d.Attack == null);
        NVector2 spot = FarSpot(60f, 14);
        int tower = FirstBuilding(1, spot, d => d.Attack is AttackDef a && a.ProjectileTypeId >= 0);
        if (!Check(keeper >= 0 && filler >= 0 && tower >= 0, $"(K) keeper {keeper}, filler {filler}, tower {tower}")) return;
        BuildingDef towerDef = Data.Buildings[W.Buildings.TypeId[tower]];
        AttackDef towerAttack = towerDef.Attack!;
        NVector2 cspot = FarSpot(towerAttack.Range + 20f, 14);
        int c = Spawn(0, Swinger, cspot);
        bool aliased = c == tower && U.Generation[c] == W.Buildings.Generation[tower];
        GD.Print($"(K) tower {towerDef.Key} in building slot {tower} gen {W.Buildings.Generation[tower]}; the Catapult in unit slot {c} gen {(c >= 0 ? U.Generation[c] : -1)}: handles alias {aliased}");
        if (!Check(c >= 0 && aliased, "(K) the tower's and the Catapult's handles do not alias")) return;
        int d = Dummy(cspot + new NVector2(-12f, 0f));
        _baitOut = FarSpot(towerAttack.Range + 20f, 4);
        _baitIn = spot + new NVector2(0f, Math.Min(towerAttack.Range - 4f, 10f));
        _bait = Spawn(0, Still, _baitOut);
        Sim.Enqueue(Command.HoldPosition(0, Handle(_bait)));
        _keepAlive.AddRange(new[] { c, d, _bait });
        // The tower's latency: the bait in on tick t, the tower's shot on t + L (staggered scans: re-measured on each try).
        _baitAt = W.TickNumber + 1;
        _baitOutAt = -1;
        int fired = -1;
        for (int f = 0; f < 60 * 10 && fired < 0; f++)
        {
            int before = W.TickNumber;
            Frame(1.0 / 60.0);
            if (W.TickNumber != before && NewBuildingShots(c).Building > 0) fired = W.TickNumber;
        }
        int latency = fired - _baitAt;
        _baitOutAt = W.TickNumber + 1;
        for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
        if (!Check(fired > 0 && latency > 0, $"(K) the tower never shot the bait (latency {latency})")) return;
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        bool hit = false;
        for (int attempt = 0; attempt < 8 && !hit; attempt++)
        {
            // A natural release first (the Catapult fires at its dummy); the next release is that plus its cooldown.
            int natural = -1;
            for (int f = 0; f < 60 * 20 && natural < 0; f++)
            {
                int before = W.TickNumber;
                Frame(1.0 / 60.0);
                if (W.TickNumber != before && NewShots(Handle(c)) > 0) natural = W.TickNumber;
            }
            if (!Check(natural >= 0, "(K) the Catapult never fired at its dummy")) break;
            int next = natural + _attack.CooldownTicks;
            _baitAt = next - latency;
            _baitOutAt = next + 2;
            (_forceSlot, _forceDummy, _forceTo, _releaseTick) = (c, d, U.Position[c] + new NVector2(-3f, 0f), -1);
            int towerTick = -1, aliasShots = 0, catShots = 0, hidden = 0, lastAway = -1;
            var note = UnitViews.SwingNote.None;
            for (int f = 0; f < 60 * 20; f++)
            {
                int before = W.TickNumber;
                Frame(1.0 / 60.0);
                if (W.TickNumber != before)
                {
                    var n = NewBuildingShots(c);
                    if (n.Building > 0 && towerTick < 0 && W.TickNumber >= _baitAt) towerTick = W.TickNumber;
                    if (_releaseTick >= 0 && W.TickNumber == _releaseTick) { aliasShots = n.Aliasing; catShots = NewShots(Handle(c)); }
                }
                if (_releaseTick < 0 || W.TickNumber < _releaseTick) continue;
                if (W.TickNumber >= CooldownEnd - 2) break;
                if (note == UnitViews.SwingNote.None) note = Units.NoteOf(W, c);
                if (Units.ShotHidden(c)) hidden++;
                if (Units.ShownSwing(c) > 0f) lastAway = W.TickNumber - _releaseTick;
            }
            int release = _releaseTick;
            _forceSlot = _forceDummy = -1;
            hit = towerTick == release && release >= 0;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(K) try {attempt}: Catapult release tick {release} (predicted {next}), tower shot on {towerTick}; on the release tick the Catapult's own new shots {catShots}, the tower's with the Catapult's handle {aliasShots}; noted {note}, stone hidden on {hidden} frames, arm last away {lastAway} ticks after the release"));
            if (hit)
                Check(catShots == 0 && aliasShots > 0 && note == UnitViews.SwingNote.NoShot && hidden == 0 && lastAway < 10,
                    $"(K) BUG-1988: a tower's shot (aliasing {aliasShots}) on the Catapult's empty release tick: own shots {catShots}, noted {note}, stone hidden on {hidden} frames, arm last away {lastAway} (want 0, NoShot, 0, < 10)");
            else if (towerTick >= 0 && _baitAt >= 0) latency = towerTick - _baitAt;
            U.Position[d] = U.PrevPosition[d] = U.Position[c] + new NVector2(-12f, 0f);
            Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        }
        Check(hit, "(K) could not line a tower shot up with the Catapult's release tick in 8 tries");
        _keepAlive.Clear();
        _bait = _baitAt = _baitOutAt = -1;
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
