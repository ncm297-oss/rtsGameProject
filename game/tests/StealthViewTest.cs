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
/// M8-V1 criteria 3-6: hidden units look hidden. On <see cref="M8TestData.Stealth"/> (the Malazan with the forest bonus and a
/// half-second stand-still stealth on a capsule type, two figures and the Catapult), a three-player team match (the local
/// player, an ally on its team, an enemy), the views driven through the real runner (its tick hooks) at the frame times chosen.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/StealthViewTest.tscn</c>; prints "STEALTH
/// VIEW TEST PASS" or FAIL lines. Windowed with <c>-- --shots &lt;dir&gt;</c> it also saves the pictures (own and ally hidden
/// beside normal units; the eight player colours, hidden beside normal). Rows:
/// <list type="bullet">
/// <item>(O) own and ally, each of a capsule, a figure and a rigid machine: standing still they become Stealthed and are drawn
/// with the full hidden look within 0.3 s of game time; walking they lose it and are drawn normal within 0.3 s; at 60 frames a
/// second the look moves at most a quarter of its range a frame; the drawing (the capsule's transparency and overlay step, the
/// model's transparency and per-instance darkening, the machine's moving parts too) and the shared team material untouched.</item>
/// <item>(R) the recording of (O) played back: the same look at every tick. (L) a save while hidden, loaded into a fresh view: the same look.</item>
/// <item>(S) the ease at game speeds 1, 2 and 4 takes the same game time; (P) the tree paused mid-ease: the look stands still for 30 frames.</item>
/// <item>(E) an enemy's Stealthed unit the local player does not detect: not drawn, no bar, no status mark, not under the cursor;
/// detected by a detector unit, a detector tower or a unit within the proximity distance, each the local player's and each the
/// ally's (shared vision): drawn with the hidden look, its status mark drawn, under the cursor; Revealed (it struck): drawn normal.</item>
/// <item>(K) death markers (BUG-2010): killed by a Catapult's splash in a cell the local player sees, an undetected Stealthed
/// enemy figure and machine, and an enemy a Sandstorm hides (its centre inside the storm, its cell outside), leave no corpse
/// or wreck; a detected Stealthed enemy, a Revealed one and an own hidden machine leave theirs.</item>
/// <item>(F) a seeded random row: own units standing, walking and striking at random, 2,000 frames of 4 to 40 ms: no unit drawn
/// fully normal while Stealthed longer than the ease, or hidden-looking while not.</item>
/// <item>(C) M6-VH12 (BUG-2013): every one of the eight player colours, a capsule, a figure and a machine hidden beside the same
/// three seen: a hidden figure's and machine's team colour darkened by <see cref="UnitViews.HiddenTeamDarkShare"/> of the rest's
/// (the shader's two per-instance factors), a hidden capsule's overlay its own colour darkened (not grey, not black); the seen
/// ones untouched. Windowed (<c>--shots</c>): the pictures on sand and on the green upland, one halfway through the ease, the
/// mean colour drawn on each unit printed, and own hidden units beside a found enemy's (fog on, detected by proximity).</item>
/// </list>
/// </remarks>
public partial class StealthViewTest : MachineSceneBase
{
    private const string Tag = "STEALTH VIEW TEST";
    private const int Own = 0, Ally = 1, Enemy = 2;
    // The ease's bound (criterion 3): 0.3 s of game time, in ticks.
    private const double EaseBound = 0.3 * SimConstants.TicksPerSecond;
    private string? _shots;
    private int _lancer, _heavy, _crossbow, _catapult, _laborer, _mage, _tower;
    private SelectionController _sel = null!;
    private AbilityViews _abilities = null!;
    private readonly List<int> _keepAlive = new();
    // Per slot: the tick its stealth last changed as the test's own tick hook saw it (subscribed after the views').
    private readonly Dictionary<int, (bool Stealthed, int Tick)> _flips = new();

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at >= 0 && at + 1 < args.Length) _shots = args[at + 1];
        try
        {
            GetTree().Root.Size = new Vector2I(1152, 648); // headless windows are 64 x 64
            await Frames(1);
            Data = M8TestData.Stealth();
            _lancer = Data.FindUnit("malazan_wickan_lancer");
            _heavy = Data.FindUnit("malazan_heavy_infantry");
            _crossbow = Data.FindUnit("malazan_crossbowman");
            _catapult = Data.FindUnit("malazan_catapult");
            _laborer = Data.FindUnit("malazan_laborer");
            _mage = Data.FindUnit("malazan_cadre_mage");
            _tower = Data.FindBuilding("malazan_watchtower");
            StartTeamMatch(record: true);
            var (live, lastLive) = OwnRows();
            Replay replay = Runner.Recorder!.ToReplay();
            await ReplayRow(replay, live, lastLive);
            LoadRow();
            if (_shots != null && DisplayServer.GetName() != "headless") await OwnPicture();
            SpeedRows();
            await PauseRow();
            await EnemyRows();
            MarkerRows();
            FuzzRow();
            await EndTeamMatch();
            await ColourRows(_shots != null && DisplayServer.GetName() != "headless");
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish(Tag);
    }

    // ---- the match ----

    private void StartTeamMatch(bool record, int players = 3, bool fog = true)
    {
        var extra = new List<string> { "--players", players.ToString(CultureInfo.InvariantCulture) };
        if (players == 3) extra.AddRange(new[] { "--team", "1", "1", "--team", "2", "1", "--team", "3", "2" });
        StartMatch(fog: fog, extra: extra.ToArray(), record: record, drive: true);
        _sel = MatchNode.GetNode<SelectionController>("SelectionController");
        _abilities = MatchNode.GetNode<AbilityViews>("World3D/AbilityViews");
        Runner.Ticked += OnTick;
    }

    private async Task EndTeamMatch()
    {
        Runner.Ticked -= OnTick;
        _keepAlive.Clear();
        _flips.Clear();
        await EndMatch();
    }

    private void OnTick(Simulation sim)
    {
        foreach (int k in _keepAlive) if (U.Alive[k]) U.Hp[k] = Data.Units[U.TypeId[k]].Hp;
        for (int i = 0; i < U.Capacity; i++)
        {
            if (!U.Alive[i]) continue;
            bool s = W.IsStealthed(i);
            if (!_flips.TryGetValue(i, out var f) || f.Stealthed != s) _flips[i] = (s, W.TickNumber);
        }
    }

    private void Frame(double dt)
    {
        Runner.FixedFrameDelta = dt;
        Runner._Process(dt);
        Units._Process(dt);
        Combat._Process(dt);
        Shots._Process(dt);
        _abilities._Process(dt);
    }

    private double Clock => W.TickNumber + Math.Clamp(Runner.Alpha, 0.0, 1.0);

    // Units spawned on one tick: their slots, in the given order.
    private int[] SpawnAll((int Player, int Type, NVector2 At)[] wanted)
    {
        var alive = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) alive[i] = U.Alive[i];
        foreach (var w in wanted) Sim.Enqueue(Command.SpawnUnit(w.Player, w.Type, w.At));
        for (int f = 0; f < 4; f++) Frame(0.05);
        var slots = new int[wanted.Length];
        var taken = new bool[U.Capacity];
        for (int k = 0; k < wanted.Length; k++)
        {
            slots[k] = -1;
            float best = float.MaxValue;
            for (int i = 0; i < U.Capacity; i++)
            {
                if (!U.Alive[i] || alive[i] || taken[i] || U.Owner[i] != wanted[k].Player || U.TypeId[i] != wanted[k].Type) continue;
                float d = NVector2.DistanceSquared(U.Position[i], wanted[k].At);
                if (d < best) (best, slots[k]) = (d, i);
            }
            if (slots[k] >= 0) taken[slots[k]] = true;
        }
        return slots;
    }

    // A flat open spot (no tree within 3 cells, so no forest stealth) with no live unit or building within `far` m.
    private NVector2 FarSpot(float far, int reach = 5)
    {
        for (int skip = 0; skip < 6000; skip += 5)
        {
            NVector2 p = FlatSpot(skip, reach);
            bool ok = true;
            for (int i = 0; i < U.Capacity && ok; i++)
                if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
            for (int i = 0; i < W.Buildings.Capacity && ok; i++)
                if (W.Buildings.Alive[i]) ok = NVector2.Distance(W.NavGrid.CellCenter(W.Buildings.Cell[i] % W.NavGrid.Width, W.Buildings.Cell[i] / W.NavGrid.Width), p) > far;
            if (ok) return p;
        }
        throw new InvalidOperationException("no free flat spot left");
    }

    // ---- (O): own and ally ----

    private record struct Watch(string Label, int Slot, int Owner);

    private (List<(int Tick, int Slot, float Look)> Live, int LastTick) OwnRows()
    {
        var live = new List<(int Tick, int Slot, float Look)>();
        var watched = new List<Watch>();
        var wanted = new List<(int, int, NVector2)>();
        string[] names = { "capsule", "figure", "rigid machine" };
        int[] types = { _lancer, _heavy, _catapult };
        NVector2 spot = FarSpot(40f, 8);
        for (int o = 0; o < 2; o++)
            for (int k = 0; k < 3; k++)
                wanted.Add((o == 0 ? Own : Ally, types[k], spot + new NVector2(-10f + k * 10f, o == 0 ? -4f : 4f)));
        int[] slots = SpawnAll(wanted.ToArray());
        for (int k = 0; k < slots.Length; k++)
        {
            int owner = k < 3 ? Own : Ally;
            watched.Add(new Watch($"{(owner == Own ? "own" : "ally's")} {names[k % 3]}", slots[k], owner));
            if (slots[k] >= 0) Sim.Enqueue(Command.HoldPosition(owner, Handle(slots[k])));
        }
        if (!Check(Array.IndexOf(slots, -1) < 0, $"(O) spawned {string.Join(",", slots)}")) return (live, W.TickNumber);
        Camera.SetFocus(spot.X, spot.Y);
        Check(Units.DrawsModel(_heavy) && Units.DrawsModel(_catapult) && !Units.DrawsModel(_lancer),
            $"(O) want a figure, a machine and a capsule: heavy {Units.DrawsModel(_heavy)}, catapult {Units.DrawsModel(_catapult)}, lancer {Units.DrawsModel(_lancer)}");
        // Phase 1: standing still, each becomes Stealthed; phase 2: walking 3 m, each loses it; phase 3: still again.
        var hiddenAt = new Dictionary<int, double>();
        var fullAt = new Dictionary<int, double>();
        var shownAt = new Dictionary<int, double>();
        var normalAt = new Dictionary<int, double>();
        float worstStep = 0f;
        var prev = new Dictionary<int, float>();
        for (int phase = 0; phase < 3; phase++)
        {
            if (phase == 1)
                foreach (Watch w in watched) Sim.Enqueue(Command.Move(w.Owner, Handle(w.Slot), U.Position[w.Slot] + new NVector2(0f, -3f)));
            for (int f = 0; f < 60 * 3; f++)
            {
                int before = W.TickNumber;
                Frame(1.0 / 60.0);
                foreach (Watch w in watched)
                {
                    bool s = W.IsStealthed(w.Slot);
                    float look = Units.ShownHiddenLook(w.Slot);
                    if (prev.TryGetValue(w.Slot, out float p)) worstStep = Math.Max(worstStep, MathF.Abs(look - p));
                    prev[w.Slot] = look;
                    if (phase == 0 && s && !hiddenAt.ContainsKey(w.Slot)) hiddenAt[w.Slot] = _flips[w.Slot].Tick;
                    if (phase == 0 && look >= 1f && !fullAt.ContainsKey(w.Slot)) fullAt[w.Slot] = Clock;
                    if (phase == 1 && !s && !shownAt.ContainsKey(w.Slot)) shownAt[w.Slot] = _flips[w.Slot].Tick;
                    if (phase == 1 && look <= 0f && shownAt.ContainsKey(w.Slot) && !normalAt.ContainsKey(w.Slot)) normalAt[w.Slot] = Clock;
                }
                if (W.TickNumber != before)
                {
                    // The look at this tick, alpha 0.5 (the replay compares it), then the frame's own drawing again.
                    Units.Sync(W, 0.5f, 0f);
                    foreach (Watch w in watched) live.Add((W.TickNumber, w.Slot, Units.ShownHiddenLook(w.Slot)));
                    Units.Sync(W, (float)Runner.Alpha, 0f);
                }
                if (phase == 0 && fullAt.Count == watched.Count && f > 30) break;
                if (phase == 1 && normalAt.Count == watched.Count && f > 30) break;
            }
            if (phase == 0) CheckDrawing(watched, hidden: true);
            if (phase == 1) CheckDrawing(watched, hidden: false);
        }
        foreach (Watch w in watched)
        {
            double inLag = fullAt.TryGetValue(w.Slot, out double fa) && hiddenAt.TryGetValue(w.Slot, out double ha) ? fa - ha : double.NaN;
            double outLag = normalAt.TryGetValue(w.Slot, out double na) && shownAt.TryGetValue(w.Slot, out double sa) ? na - sa : double.NaN;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(O) {w.Label} (slot {w.Slot}): Stealthed on tick {(hiddenAt.TryGetValue(w.Slot, out double h2) ? h2 : -1)}, the full hidden look {inLag:F2} ticks later; seen on tick {(shownAt.TryGetValue(w.Slot, out double s2) ? s2 : -1)}, drawn normal {outLag:F2} ticks later"));
            Check(inLag >= 0 && inLag <= EaseBound, $"(O) {w.Label}: the hidden look took {inLag:F2} ticks (bound {EaseBound})");
            Check(outLag >= 0 && outLag <= EaseBound, $"(O) {w.Label}: the normal look took {outLag:F2} ticks (bound {EaseBound})");
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(O) at 60 frames a second and speed 1 the look moved at most {worstStep:F3} a frame"));
        Check(worstStep <= 0.25f, $"(O) the look moved {worstStep:F3} in one frame (bound 0.25)");
        _ownWatched = watched;
        return (live, W.TickNumber);
    }

    private List<Watch> _ownWatched = new();

    // The drawing of each watched unit at the full hidden look (or the normal one): a capsule's transparency and overlay step, a
    // model's (and its moving parts') transparency and per-instance darkening; the model's team material the shared one.
    private void CheckDrawing(List<Watch> watched, bool hidden)
    {
        float wantClear = hidden ? 1f - UnitViews.HiddenOpacity : 0f, wantDark = hidden ? UnitViews.HiddenDarkness : 0f;
        foreach (Watch w in watched)
        {
            MeshInstance3D view = Units.ViewOf(w.Slot)!;
            MeshInstance3D? model = Units.ModelMeshOf(w.Slot);
            string what;
            bool ok;
            if (model == null)
            {
                Material? overlay = view.MaterialOverlay;
                bool overlayOk = hidden ? overlay == Units.DarkMaterial(W, w.Slot, UnitViews.HiddenDarkLevels) : !Units.IsDarkMaterial(overlay);
                ok = MathF.Abs(view.Transparency - wantClear) < 1e-4f && overlayOk;
                what = string.Create(CultureInfo.InvariantCulture, $"capsule transparency {view.Transparency:F3}, overlay step {Units.ShownDarkLevel(w.Slot)}");
            }
            else
            {
                float dark = (float)model.GetInstanceShaderParameter(UnitViews.HiddenDarkName);
                float teamDark = (float)model.GetInstanceShaderParameter(UnitViews.HiddenTeamDarkName);
                ok = MathF.Abs(model.Transparency - wantClear) < 1e-4f && MathF.Abs(dark - wantDark) < 1e-4f
                    && MathF.Abs(teamDark - wantDark * UnitViews.HiddenTeamDarkShare) < 1e-4f;
                int team = Units.Models!.TeamSurface(U.TypeId[w.Slot]);
                ok &= model.GetSurfaceOverrideMaterial(team) == Units.Models.TeamMaterial(U.TypeId[w.Slot], U.Owner[w.Slot]);
                int parts = 0;
                foreach (MeshInstance3D part in Units.PartMeshesOf(w.Slot))
                {
                    parts++;
                    ok &= MathF.Abs(part.Transparency - wantClear) < 1e-4f && MathF.Abs((float)part.GetInstanceShaderParameter(UnitViews.HiddenDarkName) - wantDark) < 1e-4f
                        && MathF.Abs((float)part.GetInstanceShaderParameter(UnitViews.HiddenTeamDarkName) - wantDark * UnitViews.HiddenTeamDarkShare) < 1e-4f;
                }
                what = string.Create(CultureInfo.InvariantCulture, $"model transparency {model.Transparency:F3}, darkening {dark:F3} (team colour {teamDark:F3}), {parts} moving parts, the shared team material {model.GetSurfaceOverrideMaterial(team) == Units.Models.TeamMaterial(U.TypeId[w.Slot], U.Owner[w.Slot])}");
            }
            GD.Print($"(O) {w.Label} {(hidden ? "hidden" : "seen")}: {what}");
            Check(ok && Units.IsShown(w.Slot), $"(O) {w.Label} {(hidden ? "hidden" : "seen")}: {what}, shown {Units.IsShown(w.Slot)}");
        }
    }

    // ---- (R) and (L) ----

    private async Task ReplayRow(Replay replay, List<(int Tick, int Slot, float Look)> live, int lastLive)
    {
        var byTick = new Dictionary<(int, int), float>();
        foreach (var r in live) byTick[(r.Tick, r.Slot)] = r.Look;
        var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(other);
        ReplayError refused = other.StartReplay(Data, replay, LaunchOptions.Parse(new[] { "--mute" }), "stealth-view-test.rts-replay");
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
            foreach (Watch w in _ownWatched)
            {
                if (!byTick.TryGetValue((pw.TickNumber, w.Slot), out float want)) continue;
                compared++;
                float look = views.ShownHiddenLook(w.Slot);
                if (look != want && differ++ == 0) first = string.Create(CultureInfo.InvariantCulture, $"tick {pw.TickNumber} {w.Label}: live {want:F4}, playback {look:F4}");
            }
        }
        GD.Print($"(R) the own rows played back: {compared} unit ticks compared, {differ} differ {first}");
        Check(compared > 0 && compared >= live.Count - 6 * 3 && differ == 0, $"(R) {compared} of {live.Count} compared, {differ} differ: {first}");
        RemoveChild(other);
        other.QueueFree();
        await Frames(1);
    }

    private void LoadRow()
    {
        // Settled: every watched unit standing still and hidden for longer than the ease.
        for (int f = 0; f < 60 * 2; f++) Frame(1.0 / 60.0);
        Units.Sync(W, 0.5f, 0f);
        using var stream = new MemoryStream();
        Simulation? loaded = Sim.TrySave(stream, out _) && (stream.Position = 0) == 0 && Simulation.TryLoad(Data, stream, out Simulation? l, out _) ? l : null;
        if (!Check(loaded != null, "(L) the save did not load")) return;
        var fresh = new UnitViews();
        AddChild(fresh);
        fresh.Bind(Data, loaded!.World.Units.Capacity, MatchNode.PlayerRgb);
        fresh.Sync(loaded.World, 0.5f, 0f);
        int differ = 0, hidden = 0;
        foreach (Watch w in _ownWatched)
        {
            if (Units.ShownHiddenLook(w.Slot) >= 1f) hidden++;
            if (fresh.ShownHiddenLook(w.Slot) != Units.ShownHiddenLook(w.Slot)) differ++;
        }
        GD.Print($"(L) saved on tick {W.TickNumber} with {hidden} of {_ownWatched.Count} watched units hidden; a fresh view of the loaded match draws {differ} of them differently");
        Check(hidden == _ownWatched.Count && differ == 0, $"(L) {hidden} hidden, {differ} differ after the load");
        RemoveChild(fresh);
        fresh.QueueFree();
    }

    // ---- (S) and (P) ----

    private void SpeedRows()
    {
        Watch w = _ownWatched[1]; // the own figure
        var took = new List<double>();
        foreach (double speed in new[] { 1.0, 2.0, 4.0 })
        {
            Runner.GameSpeed = speed;
            // Walk (seen), then stand: the ease in, from the tick it is Stealthed to the full look, in game ticks.
            Sim.Enqueue(Command.Move(Own, Handle(w.Slot), U.Position[w.Slot] + new NVector2(0f, speed == 2.0 ? 2f : -2f)));
            double from = -1, full = -1;
            bool seen = false;
            for (int f = 0; f < 60 * 6 && full < 0; f++)
            {
                Frame(1.0 / 60.0);
                seen |= !W.IsStealthed(w.Slot);
                if (seen && from < 0 && W.IsStealthed(w.Slot)) from = _flips[w.Slot].Tick;
                if (from >= 0 && Units.ShownHiddenLook(w.Slot) >= 1f) full = Clock;
            }
            took.Add(full - from);
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(S) game speed {speed:0}: Stealthed on tick {from}, the full look {full - from:F2} game ticks later"));
        }
        Runner.GameSpeed = 1.0;
        // Each frame at speed s and 60 fps moves the clock s / 3 ticks: the measured ease is the ease rounded up to a frame.
        bool ok = true;
        for (int k = 0; k < took.Count; k++) ok &= took[k] >= UnitViews.HiddenEaseTicks - 1e-6 && took[k] <= UnitViews.HiddenEaseTicks + (1 << k) / 3.0 + 1e-6;
        Check(ok, $"(S) the ease took {string.Join(" / ", took)} game ticks at speeds 1 / 2 / 4 (want {UnitViews.HiddenEaseTicks} plus at most a frame)");
    }

    private async Task PauseRow()
    {
        Watch w = _ownWatched[0]; // the own capsule
        ProcessMode = ProcessModeEnum.Always;
        MatchNode.ProcessMode = ProcessModeEnum.Pausable;
        Runner.FixedFrameDelta = 1.0 / 60.0;
        Runner.ProcessMode = ProcessModeEnum.Inherit;
        Sim.Enqueue(Command.Move(Own, Handle(w.Slot), U.Position[w.Slot] + new NVector2(1.5f, 0f)));
        bool paused = false, still = true;
        float look = -1f;
        int tick = 0;
        for (int f = 0; f < 60 * 8 && !paused; f++)
        {
            await Frames(1);
            float now = Units.ShownHiddenLook(w.Slot);
            if (now > 0.1f && now < 0.9f)
            {
                GetTree().Paused = true;
                paused = true;
                look = now;
                tick = W.TickNumber;
            }
        }
        for (int f = 0; f < 30 && paused; f++)
        {
            await Frames(1);
            still &= Units.ShownHiddenLook(w.Slot) == look && W.TickNumber == tick;
        }
        GetTree().Paused = false;
        Runner.ProcessMode = ProcessModeEnum.Disabled;
        MatchNode.ProcessMode = ProcessModeEnum.Inherit;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(P) paused mid-ease at look {look:F3} (tick {tick}): still for 30 frames {still}"));
        Check(paused && still, $"(P) paused {paused}, still {still}");
    }

    // ---- (E): enemies ----

    private enum Detect { Unit, Tower, Proximity }

    private async Task EnemyRows()
    {
        foreach (int owner in new[] { Own, Ally })
            foreach (Detect how in new[] { Detect.Unit, Detect.Tower, Detect.Proximity })
                await EnemyRow(how, owner);
        await RevealedRow();
    }

    // An enemy Heavy standing still at a spot the local player sees (a Laborer of its own 7 m off: no detector, beyond the
    // proximity distance); hidden, then a detector of `owner` comes: drawn with the hidden look.
    private async Task EnemyRow(Detect how, int owner)
    {
        string label = $"(E) {how} of the {(owner == Own ? "local player" : "ally")}";
        NVector2 spot = FarSpot(45f, 6);
        int[] s = SpawnAll(new[] { (Enemy, _heavy, spot), (Own, _laborer, spot + new NVector2(7f, 0f)) });
        int e = s[0], watcher = s[1];
        if (!Check(e >= 0 && watcher >= 0, $"{label}: spawned {e} {watcher}")) return;
        Sim.Enqueue(Command.HoldPosition(Enemy, Handle(e)));
        Sim.Enqueue(Command.HoldPosition(Own, Handle(watcher)));
        _keepAlive.AddRange(new[] { e, watcher });
        Camera.SetFocus(spot.X, spot.Y);
        await Frames(2);
        for (int f = 0; f < 60 * 3 && !(W.IsStealthed(e) && !W.Fog.CanSeeUnit(Own, e)); f++) Frame(1.0 / 60.0);
        for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
        string hiddenState = State(e);
        int cell = (int)(U.Position[e].Y / Rts.Sim.Map.MapConstants.CellSize) * W.NavGrid.Width + (int)(U.Position[e].X / Rts.Sim.Map.MapConstants.CellSize);
        bool unseen = W.IsStealthed(e) && !W.IsDetectedBy(Own, e) && W.Fog.IsVisible(Own, cell);
        Check(unseen, $"{label}: the enemy is not set up hidden in a seen cell: {hiddenState}");
        Check(!Units.IsShown(e) && !HasBar(e) && !HasMark(e) && !UnderCursor(e), $"{label}: an undetected Stealthed enemy is drawn or picked: {hiddenState}");
        // The detector.
        switch (how)
        {
            case Detect.Unit:
                SpawnAll(new[] { (owner, _mage, spot + new NVector2(0f, 8f)) });
                break;
            case Detect.Proximity:
                SpawnAll(new[] { (owner, _laborer, spot + new NVector2(0f, 2.5f)) });
                break;
            case Detect.Tower:
                BuildingDef def = Data.Buildings[_tower];
                NVector2 centre = spot + new NVector2(-12f, 0f);
                NVector2 anchor = centre - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
                Sim.Enqueue(Command.SpawnBuilding(owner, _tower, anchor));
                break;
        }
        for (int f = 0; f < 60 * 2 && !(W.IsDetectedBy(Own, e) && Units.IsShown(e)); f++) Frame(1.0 / 60.0);
        for (int f = 0; f < 3; f++) Frame(1.0 / 60.0);
        string seenState = State(e);
        GD.Print($"{label}: undetected {hiddenState}; detected {seenState}");
        Check(W.IsStealthed(e) && W.IsDetectedBy(Own, e), $"{label}: not detected: {seenState}");
        Check(Units.IsShown(e) && Units.ShownHiddenLook(e) == 1f && HasMark(e) && UnderCursor(e), $"{label}: a detected Stealthed enemy: {seenState}");
    }

    // An enemy Crossbowman standing still hidden shoots a held unit of the local player: from its first hit it is Revealed,
    // seen and drawn normal.
    private async Task RevealedRow()
    {
        const string label = "(E) Revealed";
        NVector2 spot = FarSpot(45f, 7);
        int[] s = SpawnAll(new[] { (Enemy, _crossbow, spot), (Own, _laborer, spot + new NVector2(9f, 0f)) });
        int c = s[0], target = s[1];
        if (!Check(c >= 0 && target >= 0, $"{label}: spawned {c} {target}")) return;
        Sim.Enqueue(Command.HoldPosition(Enemy, Handle(c)));
        Sim.Enqueue(Command.HoldPosition(Own, Handle(target)));
        _keepAlive.AddRange(new[] { c, target });
        Camera.SetFocus(spot.X, spot.Y);
        await Frames(2);
        for (int f = 0; f < 60 * 3 && !W.IsStealthed(c); f++) Frame(1.0 / 60.0);
        for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
        bool hiddenFirst = W.IsStealthed(c) && !Units.IsShown(c);
        Sim.Enqueue(Command.Attack(Enemy, Handle(c), Handle(target), false));
        int revealed = -1, seenNormal = -1, framesRevealedNotNormal = 0;
        for (int f = 0; f < 60 * 6 && seenNormal < 0; f++)
        {
            Frame(1.0 / 60.0);
            bool isRevealed = U.Statuses.HasStealth(c) && !W.IsStealthed(c);
            if (isRevealed && revealed < 0) revealed = W.TickNumber;
            if (revealed >= 0 && isRevealed && Units.IsShown(c))
            {
                if (Units.ShownHiddenLook(c) == 0f) seenNormal = W.TickNumber;
                else framesRevealedNotNormal++;
            }
        }
        GD.Print($"{label}: hidden first {hiddenFirst}; Revealed on tick {revealed}, drawn normal from tick {seenNormal} ({framesRevealedNotNormal} frames shown Revealed with a hidden look); {State(c)}");
        Check(hiddenFirst && revealed > 0 && seenNormal >= 0 && seenNormal - revealed <= 5 && framesRevealedNotNormal == 0,
            $"{label}: hidden first {hiddenFirst}, revealed {revealed}, normal {seenNormal}, frames with a hidden look {framesRevealedNotNormal}");
        Sim.Enqueue(Command.Stop(Enemy, Handle(c)));
    }

    private string State(int e) => string.Create(CultureInfo.InvariantCulture,
        $"Stealthed {W.IsStealthed(e)}, detected {W.IsDetectedBy(Own, e)}, can see {W.Fog.CanSeeUnit(Own, e)}, drawn {Units.IsShown(e)}, look {Units.ShownHiddenLook(e):F2}, bar {HasBar(e)}, mark {HasMark(e)}, under the cursor {UnderCursor(e)}");

    // Whether the hp bars draw slot e: bars are drawn for hurt units, so it is hurt a little first (the stealth rules don't see it).
    private bool HasBar(int e)
    {
        int hp = U.Hp[e];
        U.Hp[e] = Math.Max(1, hp - 1);
        Combat.Sync(W, 0.5f);
        bool found = false;
        for (int k = 0; k < Combat.ShownBars && !found; k++) found = Combat.BarSlot(k) == e;
        U.Hp[e] = hp;
        Combat.Sync(W, 0.5f);
        return found;
    }

    private bool HasMark(int e)
    {
        for (int k = 0; k < _abilities.ShownMarkers; k++) if (_abilities.MarkerAt(k).Unit == e) return true;
        return false;
    }

    private bool UnderCursor(int e)
    {
        Units.Sync(W, (float)Runner.Alpha, 0f);
        if (!_sel.TryScreenPosition(e, out Vector2 px)) return false;
        return _sel.EnemyAt(px, out EntityHandle h, out bool b) && !b && h.Index == e;
    }

    // ---- (K): death markers (BUG-2010) ----

    private enum Victim { Undetected, UndetectedMachine, InStorm, Detected, Revealed, OwnHidden }

    private void MarkerRows()
    {
        foreach (Victim v in Enum.GetValues<Victim>()) MarkerRow(v);
    }

    // One victim killed by the splash of an own Catapult aimed at a bait unit beside it (the victim itself when it can be
    // targeted), its hp held at 1; then the markers at its death point: none for a unit the player never saw, its own for one
    // the player saw (a machine's wreck for the own machine).
    private void MarkerRow(Victim kind)
    {
        string label = $"(K) {kind}";
        float range = Data.Units[_catapult].Attack.Range, minRange = Data.Units[_catapult].Attack.MinRange;
        float proximity = Data.Rules.StealthProximity;
        NVector2 spot = FarSpot(60f, 8);
        Camera.SetFocus(spot.X, spot.Y);
        NVector2 dir = new(1f, 0f), side = new(0f, 1f);
        int victimType = kind switch
        {
            Victim.UndetectedMachine or Victim.OwnHidden => _catapult,
            Victim.InStorm => _laborer,
            Victim.Revealed => _crossbow,
            _ => _heavy,
        };
        int victimOwner = kind == Victim.OwnHidden ? Own : Enemy;
        NVector2 at = spot;
        int storm = -1;
        if (kind == Victim.InStorm && !StormSpot(spot, out at, out dir, out storm, label)) return;
        if (kind == Victim.InStorm) side = new NVector2(-dir.Y, dir.X);
        // The bait (an enemy Laborer, no stealth) on the far side, clear of the victim's body, within the splash.
        float baitGap = Data.Units[victimType].Radius + Data.Units[_laborer].Radius + 0.6f;
        NVector2 baitAt = at + dir * baitGap;
        // The own watcher on the near side: past the proximity distance for an undetected one (inside the machine's minimum
        // range, so the hidden Catapult has nobody to shoot), within it for the detected one.
        float watch = kind switch
        {
            Victim.Detected => Math.Min(2.5f, proximity * 0.8f),
            Victim.UndetectedMachine => (proximity + minRange) / 2f,
            Victim.InStorm => 7f,
            _ => 7f,
        };
        NVector2 watcherAt = kind == Victim.InStorm ? baitAt + dir * watch : at - dir * watch;
        bool direct = kind == Victim.Revealed;
        NVector2 aim = direct ? at : baitAt;
        NVector2 shooterAt = kind == Victim.InStorm ? aim + dir * (range - 1.5f) + side * 3f : aim - dir * (range - 1.5f) + side * 3f;
        var wanted = new List<(int, int, NVector2)> { (victimOwner, victimType, at), (Own, _laborer, watcherAt), (Own, _catapult, shooterAt) };
        if (!direct) wanted.Add((Enemy, _laborer, baitAt));
        if (kind == Victim.Revealed) wanted.Add((Own, _laborer, at + side * 9f)); // the Crossbowman's target
        int[] s = SpawnAll(wanted.ToArray());
        if (!Check(Array.IndexOf(s, -1) < 0, $"{label}: spawned {string.Join(",", s)}")) return;
        int v = s[0], watcher = s[1], shooter = s[2], bait = direct ? v : s[3];
        foreach (int k in s) Sim.Enqueue(Command.HoldPosition(U.Owner[k], Handle(k)));
        var keep = new List<int> { watcher, shooter };
        if (!direct) keep.Add(bait);
        if (kind == Victim.Revealed) keep.Add(s[3]);
        _keepAlive.AddRange(keep);
        // Settle: hidden (Stealthed, or in the storm out of the player's sight), and for the Revealed one, striking.
        for (int f = 0; f < 60 * 3 && !W.IsStealthed(v) && kind != Victim.InStorm; f++) Frame(1.0 / 60.0);
        // Past the look's ease.
        for (int f = 0; f < 30; f++) Frame(1.0 / 60.0);
        bool wasStealthed = W.IsStealthed(v);
        if (kind == Victim.Revealed)
        {
            Sim.Enqueue(Command.Attack(Enemy, Handle(v), Handle(s[3]), false));
            for (int f = 0; f < 60 * 4 && !(!W.IsStealthed(v) && Units.IsShown(v)); f++) Frame(1.0 / 60.0);
            for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
        }
        string before = State(v);
        bool seenCell = W.Fog.IsVisible(Own, FogView.CellOf(W.Fog.Width, W.Fog.Height, U.Position[v]));
        bool setUp = kind switch
        {
            Victim.Undetected or Victim.UndetectedMachine => W.IsStealthed(v) && !W.IsDetectedBy(Own, v) && !Units.IsShown(v),
            Victim.InStorm => storm >= 0 && W.Zones.Alive[storm] && !Units.IsShown(v),
            Victim.Detected => W.IsStealthed(v) && W.IsDetectedBy(Own, v) && Units.IsShown(v),
            Victim.Revealed => wasStealthed && !W.IsStealthed(v) && Units.IsShown(v),
            _ => W.IsStealthed(v) && Units.IsShown(v) && Units.ShownHiddenLook(v) >= 1f,
        };
        if (!Check(setUp && seenCell, $"{label}: not set up (seen cell {seenCell}): {before}")) return;
        long unseenBefore = Combat.UnseenDeaths;
        int wrecksBefore = Combat.WrecksShownOf(_catapult);
        EntityHandle vh = Handle(v);
        U.Hp[v] = 1;
        Sim.Enqueue(Command.Attack(Own, Handle(shooter), Handle(bait), false));
        int died = -1;
        bool drawnAtDeath = false, stealthedAtDeath = false;
        NVector2 last = U.Position[v];
        for (int f = 0; f < 60 * 15 && died < 0; f++)
        {
            Frame(1.0 / 60.0);
            if (U.IsAlive(vh))
            {
                U.Hp[v] = 1;
                drawnAtDeath = Units.IsShown(v);
                stealthedAtDeath = W.IsStealthed(v);
                last = U.Position[v];
            }
            else died = W.TickNumber;
        }
        if (!Check(died >= 0, $"{label}: the victim never died ({State(v)})")) return;
        for (int f = 0; f < 4; f++) Frame(1.0 / 60.0);
        int shown = 0, pending = 0, wreck = 0;
        DeathMarkers m = Combat.Markers;
        for (int k = 0; k < m.Capacity; k++)
        {
            if (!m.Active[k] || m.IsBuilding[k] || m.Type[k] != victimType || m.Owner[k] != victimOwner || NVector2.Distance(m.Position[k], last) > 0.75f) continue;
            if (Combat.MarkerPending(k)) pending++;
            else if (Combat.MarkerShown(k) != 0) shown++;
            if (Combat.MarkerShown(k) == 3) wreck++;
        }
        long unseen = Combat.UnseenDeaths - unseenBefore;
        int wrecks = Combat.WrecksShownOf(_catapult) - wrecksBefore;
        bool hiddenKind = kind is Victim.Undetected or Victim.UndetectedMachine or Victim.InStorm;
        string msg = $"{label}: before the kill {before}; died on tick {died} (drawn the frame before {drawnAtDeath}, Stealthed {stealthedAtDeath}): markers shown {shown}, held back {pending}, wreck {wreck}, new wrecks {wrecks}, unseen deaths +{unseen}";
        GD.Print(msg);
        if (hiddenKind) Check(!drawnAtDeath && shown == 0 && pending == 0 && wrecks == 0 && unseen == 1, msg);
        else
        {
            bool wantWreck = victimType == _catapult && Units.DrawsModel(_catapult);
            Check(drawnAtDeath && shown == 1 && pending == 0 && unseen == 0 && (wreck == 1) == wantWreck, msg);
            if (kind == Victim.OwnHidden) Check(stealthedAtDeath, $"{label}: the own machine was not Stealthed when it died: {msg}");
        }
        foreach (int k in keep) _keepAlive.Remove(k);
        foreach (int k in s) if (U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
    }

    // An enemy Priest's Sandstorm (blocks vision) at `spot`, and a point inside it whose cell centre is outside (so the cell
    // stays seen while a unit there is hidden by its own centre, BUG-0360): `at`, the outward direction `dir`.
    private bool StormSpot(NVector2 spot, out NVector2 at, out NVector2 dir, out int zone, string label)
    {
        at = spot;
        dir = new NVector2(1f, 0f);
        zone = -1;
        int priest = Data.FindUnit("whirlwind_priest");
        AbilityDef sandstorm = Data.Abilities[Data.FindAbility("sandstorm")];
        float r = sandstorm.Radius, cell = Rts.Sim.Map.MapConstants.CellSize;
        bool found = false;
        for (int a = 0; a < 32 && !found; a++)
        {
            float ang = a * MathF.PI / 16f;
            var d = new NVector2(MathF.Cos(ang), MathF.Sin(ang));
            for (float t = r - 0.3f; t > r - 0.9f && !found; t -= 0.05f)
            {
                NVector2 q = spot + d * t;
                NVector2 centre = new((MathF.Floor(q.X / cell) + 0.5f) * cell, (MathF.Floor(q.Y / cell) + 0.5f) * cell);
                if (NVector2.Distance(centre, spot) > r + 0.3f) (at, dir, found) = (q, d, true);
            }
        }
        if (!Check(found, $"{label}: no point inside the storm on a cell outside it")) return false;
        int[] p = SpawnAll(new[] { (Enemy, priest, spot) });
        if (!Check(p[0] >= 0, $"{label}: no priest")) return false;
        _keepAlive.Add(p[0]);
        Sim.Enqueue(Command.UseAbility(Enemy, Handle(p[0]), 0, spot));
        for (int f = 0; f < 60 * 4 && zone < 0; f++)
        {
            Frame(1.0 / 60.0);
            for (int k = 0; k < W.Zones.Capacity; k++)
                if (W.Zones.Alive[k] && W.Zones.Owner[k] == Enemy && W.Zones.BlocksVision(k)) zone = k;
        }
        _keepAlive.Remove(p[0]);
        return Check(zone >= 0, $"{label}: the Sandstorm never came up");
    }

    // ---- (F) ----

    private void FuzzRow()
    {
        var rng = new Random(8101);
        NVector2 spot = FarSpot(40f, 8);
        var wanted = new List<(int, int, NVector2)>();
        int[] kinds = { _lancer, _heavy, _crossbow, _catapult };
        for (int k = 0; k < 12; k++) wanted.Add((Own, kinds[k % 4], spot + new NVector2(-9f + (k % 4) * 6f, -4f + (k / 4) * 4f)));
        wanted.Add((Enemy, _laborer, spot + new NVector2(0f, 12f)));
        int[] slots = SpawnAll(wanted.ToArray());
        int dummy = slots[^1];
        var units = new List<int>(slots[..^1]);
        if (!Check(Array.IndexOf(slots, -1) < 0, "(F) spawn")) return;
        Sim.Enqueue(Command.HoldPosition(Enemy, Handle(dummy)));
        _keepAlive.Add(dummy);
        _keepAlive.AddRange(units);
        int frames = 0, badHidden = 0, badNormal = 0, flips = 0, hiddenFrames = 0;
        string first = "";
        var seenFlip = new Dictionary<int, int>();
        double ease = UnitViews.HiddenEaseTicks;
        for (int f = 0; f < 2000; f++)
        {
            if (rng.NextDouble() < 0.04)
            {
                int u = units[rng.Next(units.Count)];
                double r = rng.NextDouble();
                if (r < 0.45) Sim.Enqueue(Command.Move(Own, Handle(u), spot + new NVector2((float)(rng.NextDouble() * 20 - 10), (float)(rng.NextDouble() * 8 - 4))));
                else if (r < 0.75) Sim.Enqueue(Command.HoldPosition(Own, Handle(u)));
                else Sim.Enqueue(Command.Attack(Own, Handle(u), Handle(dummy), false));
            }
            Frame(0.004 + rng.NextDouble() * 0.036);
            frames++;
            double clock = Clock;
            foreach (int u in units)
            {
                if (!_flips.TryGetValue(u, out var fl)) continue;
                if (!seenFlip.TryGetValue(u, out int last) || last != fl.Tick) { seenFlip[u] = fl.Tick; flips++; }
                float look = Units.ShownHiddenLook(u);
                if (fl.Stealthed) hiddenFrames++;
                // Past the ease (from the flip's tick, plus the frame's place) the look must be the sim's.
                if (clock - fl.Tick <= ease + 1e-6) continue;
                if (fl.Stealthed && look < 1f && badHidden++ == 0) first = string.Create(CultureInfo.InvariantCulture, $"slot {u} Stealthed since tick {fl.Tick}, clock {clock:F2}, look {look:F3}");
                if (!fl.Stealthed && look > 0f && badNormal++ == 0) first = string.Create(CultureInfo.InvariantCulture, $"slot {u} seen since tick {fl.Tick}, clock {clock:F2}, look {look:F3}");
            }
        }
        GD.Print($"(F) seed 8101: {frames} frames of 4-40 ms over {W.TickNumber} ticks, {flips} stealth changes, {hiddenFrames} unit frames Stealthed; drawn normal while Stealthed past the ease {badHidden}, hidden-looking while not {badNormal} {first}");
        Check(flips > 20 && hiddenFrames > 1000 && badHidden == 0 && badNormal == 0, $"(F) flips {flips}, hidden frames {hiddenFrames}, bad {badHidden} / {badNormal}: {first}");
    }

    // ---- the pictures (windowed, --shots) ----

    // The own (front row) and ally (back row) capsule, figure and machine hidden, the own figure walking (seen) in front of them.
    private async Task OwnPicture()
    {
        Watch walker = _ownWatched[1];
        NVector2 mid = (U.Position[_ownWatched[0].Slot] + U.Position[_ownWatched[5].Slot]) / 2f;
        Sim.Enqueue(Command.Move(Own, Handle(walker.Slot), U.Position[walker.Slot] + new NVector2(0f, -4f)));
        for (int f = 0; f < 24; f++) Frame(1.0 / 60.0);
        var looks = new List<string>();
        foreach (Watch w in _ownWatched) looks.Add(string.Create(CultureInfo.InvariantCulture, $"{w.Label} {Units.ShownHiddenLook(w.Slot):F2}"));
        // BUG-2011: at the default zoom (40), and fully out (60).
        foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MaxZoom })
        {
            Camera.SetZoom(zoom);
            Camera.SetFocus(mid.X, mid.Y);
            await Save($"stealth-own-ally-zoom{zoom:0}", $"zoom {zoom:0}, looks: {string.Join(", ", looks)}");
        }
        Sim.Enqueue(Command.HoldPosition(Own, Handle(walker.Slot)));
        for (int f = 0; f < 60; f++) Frame(1.0 / 60.0);
    }

    // ---- (C): the eight player colours (M6-VH12, BUG-2013) ----

    private record struct ColourUnit(int Player, int Kind, bool Hidden, int Slot);

    private static readonly string[] KindNames = { "capsule", "figure", "machine" };

    // Every one of the eight player colours (two four-player matches without fog, colours 1-4 then 5-8; player 0 the local
    // player, the others its enemies): per player a capsule, a figure and a machine standing hidden (back row) beside the same
    // three walking, seen (front row). Headless the row checks each colour's drawing: a figure's and a machine's team colour
    // darkened by less than the rest (the shader's two per-instance factors), a capsule's overlay the team colour darkened, not
    // grey. Windowed (--shots) it also saves the pictures at the default zoom on sand and on the darker green upland, one
    // halfway through the ease, prints the mean colour drawn on each hidden and seen unit, and saves own hidden units beside a
    // found (detected) enemy's in a fogged match.
    private async Task ColourRows(bool pictures)
    {
        var grounds = new List<(string Name, int Level)> { ("sand", 0) };
        if (pictures) grounds.Add(("upland", 1));
        foreach ((string ground, int level) in grounds)
            for (int set = 0; set < 2; set++)
                await ColourSet(set, ground, level, pictures);
        if (!pictures) return;
        foreach ((string ground, int level) in grounds)
            foreach ((int own, int enemy) in new[] { (1, 3), (8, 2) })
                await FoundEnemyPicture(ground, level, own, enemy);
    }

    private async Task ColourSet(int set, string ground, int level, bool pictures)
    {
        string tag = string.Create(CultureInfo.InvariantCulture, $"(C) {ground}, colours {set * 4 + 1}-{set * 4 + 4}");
        var extra = new List<string> { "--players", "4" };
        for (int p = 0; p < 4; p++) extra.AddRange(new[] { "--colour", (p + 1).ToString(CultureInfo.InvariantCulture), (set * 4 + p + 1).ToString(CultureInfo.InvariantCulture) });
        StartMatch(fog: false, combat: false, extra: extra.ToArray(), drive: true); // no fight between the colours
        _sel = MatchNode.GetNode<SelectionController>("SelectionController");
        _abilities = MatchNode.GetNode<AbilityViews>("World3D/AbilityViews");
        Runner.Ticked += OnTick;
        try
        {
            NVector2? at = LevelSpot(level, 30f, 10);
            if (!Check(at != null || level != 0, $"{tag}: no open sand spot")) return;
            if (at == null) { GD.Print($"{tag}: the map has no open spot on level {level}; not run"); return; }
            NVector2 spot = at.Value;
            var wanted = new List<(int, int, NVector2)>();
            var units = new List<ColourUnit>();
            int[] types = { _lancer, _heavy, _catapult };
            for (int p = 0; p < 4; p++)
                for (int t = 0; t < 3; t++)
                {
                    float x = -16f + p * 9f + t * 3f;
                    wanted.Add((p, types[t], spot + new NVector2(x, -3.5f)));
                    wanted.Add((p, types[t], spot + new NVector2(x, 0.5f)));
                }
            int[] s = SpawnAll(wanted.ToArray());
            for (int k = 0; k < s.Length; k++) units.Add(new ColourUnit(k / 6, k % 6 / 2, k % 2 == 0, s[k]));
            if (!Check(Array.IndexOf(s, -1) < 0, $"{tag}: spawned {string.Join(",", s)}")) return;
            // A metre toward the camera first, so both rows face it (a figure's team colour is mostly on its front), then hold.
            for (int k = 0; k < s.Length; k++) Sim.Enqueue(Command.Move(wanted[k].Item1, Handle(s[k]), wanted[k].Item3 + new NVector2(0f, 1f)));
            Camera.SetZoom(CameraLimits.DefaultZoom); // BUG-2011: the default zoom, as the player sees them
            Camera.SetFocus(spot.X, spot.Y + 1f);
            bool midShot = !(pictures && set == 0 && level == 0);
            for (int f = 0; f < 120 || (f < 360 && !units.TrueForAll(c => Units.ShownHiddenLook(c.Slot) >= 1f)); f++)
            {
                if (f == 60) for (int k = 0; k < s.Length; k++) Sim.Enqueue(Command.HoldPosition(wanted[k].Item1, Handle(s[k])));
                Frame(1.0 / 60.0);
                // One picture halfway through the 0.25 s ease (every unit standing: both rows easing in together).
                float look = Units.ShownHiddenLook(s[2]);
                if (!midShot && look >= 0.42f && look <= 0.58f)
                {
                    midShot = true;
                    await Save("stealth-colours-1-4-mid-ease", string.Create(CultureInfo.InvariantCulture, $"colours 1-4 on sand halfway through the ease: the figures' look {look:F2} (tick {W.TickNumber}, clock {Clock:F2})"));
                }
            }
            for (int k = 1; k < s.Length; k += 2) Sim.Enqueue(Command.Move(wanted[k].Item1, Handle(s[k]), U.Position[s[k]] + new NVector2(0f, 6f)));
            // Until the walking row is drawn seen (the moves apply over a few ticks), at most 3 s.
            for (int f = 0; f < 30 || (f < 180 && !units.TrueForAll(c => c.Hidden ? Units.ShownHiddenLook(c.Slot) >= 1f : Units.ShownHiddenLook(c.Slot) <= 0f)); f++) Frame(1.0 / 60.0);
            ColourChecks(tag, units);
            if (!pictures) return;
            int hidden = 0, seen = 0;
            foreach (ColourUnit c in units) { if (Units.ShownHiddenLook(c.Slot) >= 1f) hidden++; else if (Units.ShownHiddenLook(c.Slot) <= 0f) seen++; }
            string name = level == 0 ? $"stealth-colours-{set * 4 + 1}-{set * 4 + 4}" : $"stealth-colours-{set * 4 + 1}-{set * 4 + 4}-{ground}";
            await Save(name, $"colours {set * 4 + 1}-{set * 4 + 4} on {ground}: {hidden} drawn hidden (back row), {seen} drawn seen (front row, walking); player 0 (left) is the local player, the others its enemies");
            await MeanColours(tag, units);
        }
        finally
        {
            await EndTeamMatch();
        }
    }

    // Criterion 2 (M6-VH12): per colour, the hidden figure's and machine's team colour darkened by less than the rest (the
    // shader's two factors), the hidden capsule's overlay its own colour darkened (not grey, not black); the seen row untouched.
    private void ColourChecks(string tag, List<ColourUnit> units)
    {
        UiText? ui = UiText.Shared;
        uint[] rgbs = ColourRgbs();
        foreach (ColourUnit c in units)
        {
            int colour = MatchNode.PlayerRgb.Length > c.Player ? Array.IndexOf(rgbs, MatchNode.PlayerRgb[c.Player]) : -1;
            string label = $"{tag} {ui?.ColourName(colour) ?? "?"} (player {c.Player}) {(c.Hidden ? "hidden" : "seen")} {KindNames[c.Kind]}";
            MeshInstance3D view = Units.ViewOf(c.Slot)!;
            MeshInstance3D? model = Units.ModelMeshOf(c.Slot);
            float look = Units.ShownHiddenLook(c.Slot);
            bool ok = c.Hidden ? look >= 1f && W.IsStealthed(c.Slot) : look <= 0f;
            string what;
            if (model == null)
            {
                var overlay = view.MaterialOverlay as StandardMaterial3D;
                Color body = Units.PlayerMaterial(c.Player)?.AlbedoColor ?? Colors.Black;
                if (c.Hidden)
                {
                    Color got = overlay?.AlbedoColor ?? Colors.Transparent, want = UnitViews.DarkOverlayColour(body, UnitViews.HiddenDarkLevels);
                    float chroma = Chroma(got), bodyChroma = Chroma(body);
                    ok &= overlay != null && overlay == Units.DarkMaterial(W, c.Slot, UnitViews.HiddenDarkLevels)
                        && MathF.Abs(got.R - want.R) < 1e-3f && MathF.Abs(got.G - want.G) < 1e-3f && MathF.Abs(got.B - want.B) < 1e-3f
                        && MathF.Abs(got.A - UnitViews.HiddenDarkness) < 1e-3f && got.R + got.G + got.B > 0.05f && chroma >= bodyChroma * 0.9f && chroma > 0f;
                    what = string.Create(CultureInfo.InvariantCulture, $"overlay ({got.R8}, {got.G8}, {got.B8}) alpha {got.A:F2} on body ({body.R8}, {body.G8}, {body.B8}): chroma {chroma:F3} (body {bodyChroma:F3})");
                }
                else
                {
                    ok &= !Units.IsDarkMaterial(view.MaterialOverlay) && view.Transparency == 0f;
                    what = $"overlay {(view.MaterialOverlay == null ? "none" : "a tint or the flash")}";
                }
            }
            else
            {
                float dark = (float)model.GetInstanceShaderParameter(UnitViews.HiddenDarkName);
                float team = (float)model.GetInstanceShaderParameter(UnitViews.HiddenTeamDarkName);
                if (c.Hidden)
                {
                    ok &= MathF.Abs(dark - UnitViews.HiddenDarkness) < 1e-4f && MathF.Abs(team - UnitViews.HiddenDarkness * UnitViews.HiddenTeamDarkShare) < 1e-4f && team < dark;
                    foreach (MeshInstance3D part in Units.PartMeshesOf(c.Slot))
                    {
                        float pd = (float)part.GetInstanceShaderParameter(UnitViews.HiddenDarkName), pt = (float)part.GetInstanceShaderParameter(UnitViews.HiddenTeamDarkName);
                        ok &= MathF.Abs(pd - dark) < 1e-4f && MathF.Abs(pt - team) < 1e-4f;
                    }
                }
                else ok &= dark == 0f && team == 0f;
                what = string.Create(CultureInfo.InvariantCulture, $"the rest darkened {dark:F3}, the team colour {team:F3}, {Units.PartMeshesOf(c.Slot).Length} moving parts");
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"{label}: look {look:F2}, {what}"));
            Check(ok, string.Create(CultureInfo.InvariantCulture, $"{label}: look {look:F2}, {what}"));
        }
    }

    private static uint[] ColourRgbs()
    {
        var rgb = new uint[UiText.ColourCount];
        for (int k = 0; k < rgb.Length; k++) rgb[k] = UiText.Shared?.ColourRgb(k) ?? 0u;
        return rgb;
    }

    // How coloured a colour is, in linear light: (max - min) / max of its channels (0 for grey or black; scaling keeps it).
    private static float Chroma(Color c)
    {
        Color l = c.SrgbToLinear();
        float max = Math.Max(l.R, Math.Max(l.G, l.B)), min = Math.Min(l.R, Math.Min(l.G, l.B));
        return max <= 0f ? 0f : (max - min) / max;
    }

    // A flat open spot on terrain level `level` (reach cells each way passable on that level, no ramp within 12 cells), with
    // no live unit or building within `far` m, the nearest to the map's middle; null when the map has none.
    private NVector2? LevelSpot(int level, float far, int reach)
    {
        var g = W.NavGrid;
        Rts.Sim.Map.Heightmap hm = W.Heightmap;
        int cx = g.Width / 2, cy = g.Height / 2;
        for (int r = 0; r < Math.Max(g.Width, g.Height); r++)
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r) continue;
                    if (x < reach || y < reach || x >= g.Width - reach || y >= g.Height - reach || hm.LevelAt(x, y) != level) continue;
                    if (UnitViews.RampDistance(hm, x, y) <= 12) continue;
                    bool ok = true;
                    for (int dy = -reach; dy <= reach && ok; dy++)
                        for (int dx = -reach; dx <= reach && ok; dx++)
                            ok = g.IsPassable(x + dx, y + dy) && hm.LevelAt(x + dx, y + dy) == level;
                    if (!ok) continue;
                    NVector2 p = g.CellCenter(x, y);
                    for (int i = 0; i < U.Capacity && ok; i++)
                        if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
                    for (int i = 0; i < W.Buildings.Capacity && ok; i++)
                        if (W.Buildings.Alive[i]) ok = NVector2.Distance(g.CellCenter(W.Buildings.Cell[i] % g.Width, W.Buildings.Cell[i] / g.Width), p) > far;
                    if (ok) return p;
                }
        return null;
    }

    // The mean colour drawn on each unit (criterion 1, a measure, not a pass / fail figure): a shot with every unit, one with
    // the hidden row taken out, one with both rows out (no unit casting a shadow in the three), so a hidden unit's pixels are
    // those its removal changed, a seen unit's likewise, and the ground is the last shot's under the hidden figure.
    private async Task MeanColours(string tag, List<ColourUnit> units)
    {
        var meshes = new List<(ColourUnit Unit, GeometryInstance3D[] Parts)>();
        foreach (ColourUnit c in units)
        {
            var parts = new List<GeometryInstance3D>();
            if (Units.ModelMeshOf(c.Slot) is MeshInstance3D m) parts.Add(m); else parts.Add(Units.ViewOf(c.Slot)!);
            foreach (MeshInstance3D part in Units.PartMeshesOf(c.Slot)) parts.Add(part);
            meshes.Add((c, parts.ToArray()));
        }
        foreach (var (_, parts) in meshes) foreach (GeometryInstance3D g in parts) g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Image all = await Shot();
        foreach (var (u, _) in meshes) if (u.Hidden) Units.ViewOf(u.Slot)!.Visible = false;
        Image noHidden = await Shot();
        foreach (var (u, _) in meshes) if (!u.Hidden) Units.ViewOf(u.Slot)!.Visible = false;
        Image none = await Shot();
        foreach (var (u, parts) in meshes)
        {
            Units.ViewOf(u.Slot)!.Visible = true;
            foreach (GeometryInstance3D g in parts) g.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        }
        Camera3D eye = GetViewport().GetCamera3D();
        UiText? ui = UiText.Shared;
        uint[] rgbs = ColourRgbs();
        for (int p = 0; p < 4; p++)
        {
            int colour = Array.IndexOf(rgbs, MatchNode.PlayerRgb[p]);
            uint rgb = rgbs[Math.Max(0, colour)];
            var line = new System.Text.StringBuilder();
            line.Append(CultureInfo.InvariantCulture, $"{tag} mean colour drawn, {ui?.ColourName(colour)} ({rgb >> 16 & 0xFF}, {rgb >> 8 & 0xFF}, {rgb & 0xFF}):");
            foreach (var (u, parts) in meshes)
            {
                if (u.Player != p) continue;
                Rect2I box = ScreenBox(eye, parts);
                (Color mean, int n) = u.Hidden ? MeanWhere(all, noHidden, box, all) : MeanWhere(noHidden, none, box, noHidden);
                line.Append(CultureInfo.InvariantCulture, $" {(u.Hidden ? "hidden" : "seen")} {KindNames[u.Kind]} ({mean.R8}, {mean.G8}, {mean.B8}) over {n} px;");
                if (u.Hidden && u.Kind == 1)
                {
                    (Color g, int gn) = MeanWhere(none, none, box, none, all: true);
                    line.Append(CultureInfo.InvariantCulture, $" the ground there ({g.R8}, {g.G8}, {g.B8}) over {gn} px;");
                }
            }
            GD.Print(line.ToString());
        }
    }

    // The screen rectangle of the meshes' world boxes (the viewport's pixels), grown by 2 px.
    private Rect2I ScreenBox(Camera3D eye, GeometryInstance3D[] parts)
    {
        Vector2 lo = new(float.MaxValue, float.MaxValue), hi = new(float.MinValue, float.MinValue);
        foreach (GeometryInstance3D g in parts)
        {
            Aabb box = g.GlobalTransform * g.GetAabb();
            for (int k = 0; k < 8; k++)
            {
                Vector2 s = eye.UnprojectPosition(box.GetEndpoint(k));
                lo = lo.Min(s);
                hi = hi.Max(s);
            }
        }
        var r = new Rect2I((int)lo.X - 2, (int)lo.Y - 2, (int)(hi.X - lo.X) + 5, (int)(hi.Y - lo.Y) + 5);
        Vector2I size = (Vector2I)GetViewport().GetTexture().GetSize();
        return r.Intersection(new Rect2I(0, 0, size.X, size.Y));
    }

    // The mean of `from`'s pixels inside `box` where `a` and `b` differ by more than 24 / 255 summed over the channels (all:
    // every pixel), and how many.
    private static (Color Mean, int Count) MeanWhere(Image a, Image b, Rect2I box, Image from, bool all = false)
    {
        double r = 0, g = 0, bl = 0;
        int n = 0;
        for (int y = box.Position.Y; y < box.End.Y; y++)
            for (int x = box.Position.X; x < box.End.X; x++)
            {
                Color ca = a.GetPixel(x, y), cb = b.GetPixel(x, y);
                if (!all && MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B) <= 24f / 255f) continue;
                Color c = from.GetPixel(x, y);
                r += c.R; g += c.G; bl += c.B;
                n++;
            }
        return n == 0 ? (Colors.Black, 0) : (new Color((float)(r / n), (float)(g / n), (float)(bl / n)), n);
    }

    // Own hidden units (a Heavy, a capsule, a Heavy) beside a found enemy's (the same three, detected by the own ones'
    // proximity, fog on), one seen of each below, in a fogged two-player match in colours `own` and `enemy` (1-based).
    private async Task FoundEnemyPicture(string ground, int level, int own, int enemy)
    {
        string[] extra = { "--players", "2", "--colour", "1", own.ToString(CultureInfo.InvariantCulture), "--colour", "2", enemy.ToString(CultureInfo.InvariantCulture) };
        StartMatch(fog: true, combat: false, extra: extra, drive: true); // no fight: only the look
        _sel = MatchNode.GetNode<SelectionController>("SelectionController");
        _abilities = MatchNode.GetNode<AbilityViews>("World3D/AbilityViews");
        Runner.Ticked += OnTick;
        try
        {
            NVector2? at = LevelSpot(level, 30f, 10);
            if (at == null) { GD.Print($"(C found) no open spot on level {level}; not run"); return; }
            NVector2 pair = at.Value;
            float gapX = Math.Min(2.6f, Data.Rules.StealthProximity * 0.85f);
            int[] kinds = { _heavy, _lancer, _heavy };
            var duo = new List<(int, int, NVector2)>();
            for (int k = 0; k < 3; k++)
            {
                duo.Add((0, kinds[k], pair + new NVector2(-gapX / 2f, -4f + k * 2.2f)));
                duo.Add((1, kinds[k], pair + new NVector2(gapX / 2f, -4f + k * 2.2f)));
            }
            duo.Add((0, _heavy, pair + new NVector2(-gapX / 2f - 2f, 4f)));
            duo.Add((1, _heavy, pair + new NVector2(gapX / 2f + 2f, 4f)));
            int[] d = SpawnAll(duo.ToArray());
            if (!Check(Array.IndexOf(d, -1) < 0, $"(C found) spawned {string.Join(",", d)}")) return;
            // A metre toward the camera first, so every figure faces it, then hold.
            for (int k = 0; k < d.Length; k++) Sim.Enqueue(Command.Move(duo[k].Item1, Handle(d[k]), duo[k].Item3 + new NVector2(0f, 1f)));
            for (int f = 0; f < 60; f++) Frame(1.0 / 60.0);
            for (int k = 0; k < d.Length; k++) Sim.Enqueue(Command.HoldPosition(duo[k].Item1, Handle(d[k])));
            _keepAlive.AddRange(d);
            for (int f = 0; f < 60 * 3; f++) Frame(1.0 / 60.0);
            for (int k = d.Length - 2; k < d.Length; k++) Sim.Enqueue(Command.Move(duo[k].Item1, Handle(d[k]), U.Position[d[k]] + new NVector2(0f, 6f)));
            for (int f = 0; f < 20; f++) Frame(1.0 / 60.0);
            int found = 0, ownHidden = 0;
            for (int k = 0; k < 6; k++)
            {
                if (duo[k].Item1 == 1 && W.IsStealthed(d[k]) && W.IsDetectedBy(0, d[k]) && Units.IsShown(d[k]) && Units.ShownHiddenLook(d[k]) >= 1f) found++;
                if (duo[k].Item1 == 0 && W.IsStealthed(d[k]) && Units.ShownHiddenLook(d[k]) >= 1f) ownHidden++;
            }
            UiText? ui = UiText.Shared;
            Camera.SetZoom(CameraLimits.DefaultZoom);
            Camera.SetFocus(pair.X, pair.Y + 1f);
            await Save($"stealth-own-vs-found-enemy-{ground}-{own}-{enemy}",
                $"on {ground}: own {ui?.ColourName(own - 1)} (left column: Heavy, capsule, Heavy), {ownHidden} of 3 hidden; the found enemy's {ui?.ColourName(enemy - 1)} (right), {found} of 3 hidden and detected; one seen of each below");
        }
        finally
        {
            await EndTeamMatch();
        }
    }

    private async Task Save(string name, string note)
    {
        Image img = await Shot();
        string path = Path.Combine(_shots!, name + ".png");
        img.SavePng(path);
        GD.Print($"screenshot {path}: {note}");
    }
}
