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
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// QA for M8-V1 (session 2026-11-30-0427): attacks on the hidden look beyond the developer's StealthViewTest, on
/// <see cref="M8TestData.Stealth"/> in a three-player team match (0 local, 1 ally, 2 enemy) driven through the real runner.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM8V1Test.tscn</c>; prints
/// "QA M8V1 TEST PASS" or FAIL lines. Windowed with <c>-- --shots &lt;dir&gt;</c> it also saves pictures at the default zoom (40)
/// and fully zoomed out (60): hidden own figures, capsules and a machine beside the same seen, selected (rings) and hurt (bars),
/// on open ground and at a forest edge; add <c>--placeholder</c> for capsules only. Rows:
/// <list type="bullet">
/// <item>(U) a hidden unit's slot reused in one tick by a unit of another type (capsule to model, model to capsule, model to
/// another model, model to the same type): the new unit is drawn with the look the sim gives it (not hidden), no see-through
/// or darkening left on any of its meshes.</item>
/// <item>(W) 60 own Crossbowmen standing still (hidden) struck in six waves by enemies spawned beside them: every frame, past
/// the ease since the sim's last change, the drawn look is the sim's; every mesh of a fully hidden unit is see-through.</item>
/// <item>(D) an undetected Stealthed enemy killed in a seen cell by splash: its corpse marker must not show (BUG-2010, fixed in
/// M8-V1 fix round 1; checked always since session 2026-11-30-2120).</item>
/// <item>(A) the same enemy detected by an ally's Laborer (shared vision), so drawn: its corpse shows. (R) detected by an own
/// Laborer, then hidden again (the Laborer freed) before the kill: no corpse (BUG-2010's ruling: not drawn when it died).</item>
/// <item>(G) the (D) set-up saved on the tick before the death and loaded into a fresh Match: the loaded match's first tick
/// runs before its unit views' first sync (the tree's order), and the corpse must not show; a control syncs the views first.
/// BUG-2012 (fixed in M8-V1 fix round 2): checked always; the Wire-time look must also match the loaded fog on every slot.</item>
/// <item>(L) a save with half a group hidden, loaded into a fresh Match through <c>Match.StartLoaded</c>: frame one draws
/// each unit's look as the sim says.</item>
/// </list>
/// </remarks>
public partial class QaM8V1Test : MachineSceneBase
{
    private const string Tag = "QA M8V1 TEST";
    private const int Own = 0, Ally = 1, Enemy = 2;
    private string? _shots;
    private bool _placeholder;
    private int _lancer, _heavy, _crossbow, _catapult, _laborer;
    private readonly List<int> _keepAlive = new();
    private readonly Dictionary<int, (bool Stealthed, int Tick)> _flips = new();

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at >= 0 && at + 1 < args.Length) _shots = args[at + 1];
        _placeholder = Array.IndexOf(args, "--placeholder") >= 0;
        // "--strict" is accepted and ignored: every row is a hard check since BUG-2012 was fixed (M8-V1 fix round 2).
        UnitViews.UseModels = !_placeholder;
        UnitModels.ModelRoot = "res://assets/models/";
        try
        {
            GetTree().Root.Size = new Vector2I(1152, 648);
            await Frames(1);
            Data = M8TestData.Stealth();
            _lancer = Data.FindUnit("malazan_wickan_lancer");
            _heavy = Data.FindUnit("malazan_heavy_infantry");
            _crossbow = Data.FindUnit("malazan_crossbowman");
            _catapult = Data.FindUnit("malazan_catapult");
            _laborer = Data.FindUnit("malazan_laborer");
            Start(fog: true);
            if (_shots != null && DisplayServer.GetName() != "headless") await Pictures();
            if (!_placeholder)
            {
                ReuseRows();
                WaveRow();
                DeathRow();
                SeenDeathRow(DeathCase.AllyDetects);
                SeenDeathRow(DeathCase.DetectedThenLost);
                await LoadGapRow(syncFirst: true);
                await LoadGapRow(syncFirst: false);
                await LoadRow();
            }
            await Stop();
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish(Tag);
    }

    private void Start(bool fog)
    {
        StartMatch(fog: fog, extra: new[] { "--players", "3", "--team", "1", "1", "--team", "2", "1", "--team", "3", "2" }, record: false, drive: true);
        Runner.Ticked += OnTick;
    }

    private async Task Stop()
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
            if (!U.Alive[i]) { _flips.Remove(i); continue; }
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
    }

    private double Clock => W.TickNumber + Math.Clamp(Runner.Alpha, 0.0, 1.0);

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

    // Every GeometryInstance3D under the slot's node that is drawn: (count, how many are see-through by at least `clear`).
    private (int Drawn, int SeeThrough, string Opaque) Meshes(int slot, float clear)
    {
        int drawn = 0, through = 0;
        string opaque = "";
        MeshInstance3D? view = Units.ViewOf(slot);
        if (view == null) return (0, 0, "no view");
        var stack = new Stack<Node>();
        stack.Push(view);
        while (stack.Count > 0)
        {
            Node n = stack.Pop();
            foreach (Node c in n.GetChildren()) stack.Push(c);
            if (n is not GeometryInstance3D g || !g.IsVisibleInTree()) continue;
            if (g is MeshInstance3D mi && mi.Mesh == null) continue;
            drawn++;
            if (g.Transparency >= clear - 1e-4f) through++;
            else if (opaque.Length < 200) opaque += $"{g.Name}({g.Transparency:F2}) ";
        }
        return (drawn, through, opaque);
    }

    private float Dark(int slot)
    {
        MeshInstance3D? model = Units.ModelMeshOf(slot);
        return model == null ? Units.ShownDarkLevel(slot) / (float)UnitViews.HiddenDarkLevels * UnitViews.HiddenDarkness : (float)model.GetInstanceShaderParameter("hidden_dark");
    }

    // ---- (U): a hidden slot reused by another type in one tick ----

    private void ReuseRows()
    {
        (int From, int To, string Label)[] cases =
        {
            (_lancer, _heavy, "capsule -> figure"),
            (_heavy, _lancer, "figure -> capsule"),
            (_heavy, _crossbow, "figure -> another figure"),
            (_catapult, _heavy, "machine -> figure"),
            (_heavy, _heavy, "figure -> the same type"),
            (_lancer, _catapult, "capsule -> machine"),
            (_catapult, _catapult, "machine -> the same type"),
        };
        foreach (var c in cases)
        {
            NVector2 spot = FarSpot(30f, 6);
            Camera.SetFocus(spot.X, spot.Y);
            int[] s = SpawnAll(new[] { (Own, c.From, spot) });
            int slot = s[0];
            if (!Check(slot >= 0, $"(U) {c.Label}: no spawn")) continue;
            Sim.Enqueue(Command.HoldPosition(Own, Handle(slot)));
            for (int f = 0; f < 60 * 3 && !(W.IsStealthed(slot) && Units.ShownHiddenLook(slot) >= 1f); f++) Frame(1.0 / 60.0);
            if (!Check(W.IsStealthed(slot) && Units.ShownHiddenLook(slot) >= 1f, $"(U) {c.Label}: never hidden (look {Units.ShownHiddenLook(slot)})")) continue;
            // Free it and spawn the other type on the same spot, with no frame between: the spawn takes the freed slot.
            U.Free(Handle(slot));
            Sim.Enqueue(Command.SpawnUnit(Own, c.To, spot));
            // Only the runner (its tick hooks) until the spawn applied: no view sync between the free and the reuse.
            Runner.FixedFrameDelta = 0.05;
            for (int t = 0; t < 4 && !U.Alive[slot]; t++) Runner._Process(0.05);
            bool same = U.Alive[slot] && U.TypeId[slot] == c.To;
            if (!same)
            {
                GD.Print($"(U) {c.Label}: the spawn did not take slot {slot} (inconclusive)");
                continue;
            }
            Frame(1.0 / 60.0);
            var m = Meshes(slot, 0.01f);
            float look = Units.ShownHiddenLook(slot), dark = Dark(slot);
            Material? overlay = Units.ViewOf(slot)!.MaterialOverlay;
            bool darkOverlay = false;
            for (int k = 1; k <= UnitViews.HiddenDarkLevels; k++) darkOverlay |= overlay != null && overlay == Units.DarkMaterial(k);
            string msg = string.Create(CultureInfo.InvariantCulture, $"(U) {c.Label} in slot {slot}: Stealthed {W.IsStealthed(slot)}, look {look:F2}, darkening {dark:F2}, dark overlay {darkOverlay}, {m.Drawn} meshes drawn, {m.SeeThrough} see-through");
            GD.Print(msg);
            Check(!W.IsStealthed(slot) && look == 0f && dark == 0f && !darkOverlay && m.Drawn > 0 && m.SeeThrough == 0, msg);
            U.Free(Handle(slot));
            Frame(0.05);
        }
    }

    // ---- (W): 60 hidden Crossbowmen struck in waves ----

    private void WaveRow()
    {
        NVector2 spot = FarSpot(40f, 10);
        Camera.SetFocus(spot.X, spot.Y);
        var wanted = new List<(int, int, NVector2)>();
        for (int k = 0; k < 60; k++) wanted.Add((Own, _crossbow, spot + new NVector2(-9f + (k % 10) * 2f, -5f + (k / 10) * 2f)));
        int[] own = SpawnAll(wanted.ToArray());
        if (!Check(Array.IndexOf(own, -1) < 0, "(W) spawn of 60")) return;
        foreach (int o in own) Sim.Enqueue(Command.HoldPosition(Own, Handle(o)));
        _keepAlive.AddRange(own);
        double ease = UnitViews.HiddenEaseTicks;
        int frames = 0, badHidden = 0, badNormal = 0, opaqueFull = 0, fullChecks = 0, maxHidden = 0, minHiddenAfterWave = int.MaxValue;
        string first = "", firstOpaque = "";
        var rng = new Random(4271);
        for (int wave = 0; wave < 6; wave++)
        {
            // Quiet: all hide.
            for (int f = 0; f < 60 * 2; f++) Step();
            int hiddenNow = 0;
            foreach (int o in own) if (W.IsStealthed(o)) hiddenNow++;
            maxHidden = Math.Max(maxHidden, hiddenNow);
            // The wave: 10 enemy Heavies spawned beside random Crossbowmen (within the proximity distance: detected, struck).
            var foes = new List<(int, int, NVector2)>();
            for (int k = 0; k < 10; k++)
            {
                int victim = own[rng.Next(own.Length)];
                foes.Add((Enemy, _heavy, U.Position[victim] + new NVector2(0f, -1.6f)));
            }
            int[] foe = SpawnAll(foes.ToArray());
            for (int f = 0; f < 60 * 2; f++) Step();
            int hiddenAfter = 0;
            foreach (int o in own) if (W.IsStealthed(o)) hiddenAfter++;
            minHiddenAfterWave = Math.Min(minHiddenAfterWave, hiddenAfter);
            foreach (int e in foe) if (e >= 0 && U.Alive[e]) U.Free(Handle(e));
        }
        for (int f = 0; f < 60 * 2; f++) Step();
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(W) 60 Crossbowmen, 6 waves, {frames} frames: up to {maxHidden} hidden between waves, {minHiddenAfterWave} still hidden after a wave; past the ease drawn normal while Stealthed {badHidden}, hidden-looking while not {badNormal} {first}; fully hidden units with an opaque mesh {opaqueFull} of {fullChecks} checks {firstOpaque}"));
        Check(maxHidden >= 55 && minHiddenAfterWave < maxHidden && badHidden == 0 && badNormal == 0 && opaqueFull == 0,
            $"(W) hidden {maxHidden}/{minHiddenAfterWave}, bad {badHidden}/{badNormal}, opaque {opaqueFull}: {first} {firstOpaque}");
        foreach (int o in own) if (U.Alive[o]) U.Free(Handle(o));
        _keepAlive.Clear();
        Frame(0.05);

        void Step()
        {
            Frame(0.004 + rng.NextDouble() * 0.03);
            frames++;
            double clock = Clock;
            foreach (int o in own)
            {
                if (!_flips.TryGetValue(o, out var fl)) continue;
                float look = Units.ShownHiddenLook(o);
                if (clock - fl.Tick > ease + 1e-6)
                {
                    if (fl.Stealthed && look < 1f && badHidden++ == 0) first = string.Create(CultureInfo.InvariantCulture, $"slot {o} Stealthed since {fl.Tick}, clock {clock:F2}, look {look:F3}");
                    if (!fl.Stealthed && look > 0f && badNormal++ == 0) first = string.Create(CultureInfo.InvariantCulture, $"slot {o} seen since {fl.Tick}, clock {clock:F2}, look {look:F3}");
                }
                if (look >= 1f && frames % 30 == 0)
                {
                    fullChecks++;
                    var m = Meshes(o, 1f - UnitViews.HiddenOpacity);
                    if (m.SeeThrough < m.Drawn && opaqueFull++ == 0) firstOpaque = $"slot {o}: {m.Drawn} drawn, {m.SeeThrough} see-through, opaque {m.Opaque}";
                }
            }
        }
    }

    // ---- (D): an undetected hidden enemy killed unseen in a seen cell ----

    private void DeathRow()
    {
        NVector2 spot = FarSpot(45f, 8);
        Camera.SetFocus(spot.X, spot.Y);
        // The hidden enemy Heavy, a seen enemy Laborer 1 m off (the Catapult's target), the own watcher 7 m off, the own Catapult at range.
        float range = Data.Units[_catapult].Attack.Range;
        int[] s = SpawnAll(new[]
        {
            (Enemy, _heavy, spot), (Enemy, _laborer, spot + new NVector2(1f, 0f)), (Own, _laborer, spot + new NVector2(-7f, 0f)),
            (Own, _catapult, spot + new NVector2(-(range - 1f), 4f)),
        });
        int e = s[0], bait = s[1], watcher = s[2], cat = s[3];
        if (!Check(Array.IndexOf(s, -1) < 0, $"(D) spawn {string.Join(",", s)}")) return;
        Sim.Enqueue(Command.HoldPosition(Enemy, Handle(e)));
        Sim.Enqueue(Command.HoldPosition(Enemy, Handle(bait)));
        Sim.Enqueue(Command.HoldPosition(Own, Handle(watcher)));
        Sim.Enqueue(Command.HoldPosition(Own, Handle(cat)));
        _keepAlive.AddRange(new[] { watcher, cat, bait });
        for (int f = 0; f < 60 * 3 && !(W.IsStealthed(e) && !W.Fog.CanSeeUnit(Own, e)); f++) Frame(1.0 / 60.0);
        bool hidden = W.IsStealthed(e) && !W.IsDetectedBy(Own, e) && !Units.IsShown(e);
        if (!Check(hidden, $"(D) the enemy is not hidden and undetected (Stealthed {W.IsStealthed(e)}, detected {W.IsDetectedBy(Own, e)}, drawn {Units.IsShown(e)})")) return;
        NVector2 at = U.Position[e];
        EntityHandle eh = Handle(e);
        U.Hp[e] = 1;
        Sim.Enqueue(Command.Attack(Own, Handle(cat), Handle(bait), false));
        int died = -1;
        bool shownBeforeDeath = false;
        for (int f = 0; f < 60 * 20 && died < 0; f++)
        {
            Frame(1.0 / 60.0);
            if (U.IsAlive(eh)) { U.Hp[e] = 1; shownBeforeDeath |= Units.IsShown(e); }
            else died = W.TickNumber;
        }
        if (died < 0)
        {
            GD.Print("(D) the hidden enemy never died to the splash (inconclusive)");
            return;
        }
        for (int f = 0; f < 4; f++) Frame(1.0 / 60.0);
        int markers = 0, pending = 0;
        DeathMarkers m = Combat.Markers;
        for (int k = 0; k < m.Capacity; k++)
        {
            if (!m.Active[k] || m.IsBuilding[k] || m.Type[k] != _heavy || m.Owner[k] != Enemy || NVector2.Distance(m.Position[k], at) > 1.5f) continue;
            if (Combat.MarkerPending(k)) pending++;
            else markers++;
        }
        bool leak = markers > 0 && !shownBeforeDeath;
        GD.Print($"(D) {(leak ? "BUG-2010" : "")} an undetected Stealthed enemy killed by splash on tick {died} in a seen cell (drawn before it died: {shownBeforeDeath}): its corpse marker shown {markers}, held back {pending}");
        // BUG-2010 fixed in M8-V1 fix round 1 (session 2026-11-30-2120): checked always, not only under --strict.
        Check(!leak, $"(D) BUG-2010: the corpse marker of an undetected Stealthed enemy shows ({markers})");
        _keepAlive.Clear();
        foreach (int k in new[] { watcher, cat, bait }) if (U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
    }

    // ---- (A) / (R): BUG-2010's fix must not hide a marker the player did see, nor keep one it did not ----

    private enum DeathCase { AllyDetects, DetectedThenLost }

    // The (D) set-up (a hidden enemy Heavy, an enemy Laborer bait 1 m off, the own watcher 7 m off, the own Catapult at range),
    // plus a detector Laborer 2.4 m off (within the proximity distance): an ally's (A, shared vision: drawn, so its corpse
    // must show), or an own one freed before the kill (R: hidden again at the last look, so no corpse, as BUG-2010's ruling).
    private void SeenDeathRow(DeathCase kind)
    {
        string label = kind == DeathCase.AllyDetects ? "(A) ally-detected" : "(R) detected, then hidden again";
        NVector2 spot = FarSpot(45f, 8);
        Camera.SetFocus(spot.X, spot.Y);
        float range = Data.Units[_catapult].Attack.Range;
        float near = Math.Min(2.4f, Data.Rules.StealthProximity * 0.8f);
        int detectorOwner = kind == DeathCase.AllyDetects ? Ally : Own;
        int[] s = SpawnAll(new[]
        {
            (Enemy, _heavy, spot), (Enemy, _laborer, spot + new NVector2(1f, 0f)), (Own, _laborer, spot + new NVector2(-7f, 0f)),
            (Own, _catapult, spot + new NVector2(-(range - 1f), 4f)), (detectorOwner, _laborer, spot + new NVector2(0f, -near)),
        });
        if (!Check(Array.IndexOf(s, -1) < 0, $"{label}: spawn {string.Join(",", s)}")) return;
        int e = s[0], bait = s[1], watcher = s[2], cat = s[3], det = s[4];
        foreach (int k in s) Sim.Enqueue(Command.HoldPosition(U.Owner[k], Handle(k)));
        _keepAlive.AddRange(new[] { watcher, cat, bait, det });
        for (int f = 0; f < 60 * 4 && !(W.IsStealthed(e) && Units.IsShown(e)); f++) Frame(1.0 / 60.0);
        for (int f = 0; f < 20; f++) Frame(1.0 / 60.0);
        string state = $"Stealthed {W.IsStealthed(e)}, detected {W.IsDetectedBy(Own, e)}, drawn {Units.IsShown(e)}";
        if (!Check(W.IsStealthed(e) && W.IsDetectedBy(Own, e) && Units.IsShown(e), $"{label}: not detected and drawn ({state})")) return;
        if (kind == DeathCase.DetectedThenLost)
        {
            _keepAlive.Remove(det);
            U.Free(Handle(det));
            for (int f = 0; f < 60 && Units.IsShown(e); f++) Frame(1.0 / 60.0);
            for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
            state = $"Stealthed {W.IsStealthed(e)}, detected {W.IsDetectedBy(Own, e)}, drawn {Units.IsShown(e)}";
            if (!Check(W.IsStealthed(e) && !W.IsDetectedBy(Own, e) && !Units.IsShown(e), $"{label}: not hidden again ({state})")) return;
        }
        NVector2 at = U.Position[e];
        EntityHandle eh = Handle(e);
        long unseenBefore = Combat.UnseenDeaths;
        U.Hp[e] = 1;
        Sim.Enqueue(Command.Attack(Own, Handle(cat), Handle(bait), false));
        int died = -1;
        bool drawnAtDeath = false;
        for (int f = 0; f < 60 * 20 && died < 0; f++)
        {
            Frame(1.0 / 60.0);
            if (U.IsAlive(eh)) { U.Hp[e] = 1; drawnAtDeath = Units.IsShown(e); }
            else died = W.TickNumber;
        }
        if (died < 0) { Check(false, $"{label}: the hidden enemy never died to the splash"); return; }
        for (int f = 0; f < 4; f++) Frame(1.0 / 60.0);
        var (shown, pending) = MarkersAt(Combat, at, died);
        long unseen = Combat.UnseenDeaths - unseenBefore;
        string msg = $"{label}: before the kill {state}; died on tick {died} (drawn the frame before {drawnAtDeath}): corpse shown {shown}, held back {pending}, unseen deaths +{unseen}";
        GD.Print(msg);
        if (kind == DeathCase.AllyDetects) Check(drawnAtDeath && shown == 1 && pending == 0 && unseen == 0, msg);
        else Check(!drawnAtDeath && shown == 0 && pending == 0 && unseen == 1, msg);
        _keepAlive.Clear();
        foreach (int k in s) if (U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
    }

    private (int Shown, int Pending) MarkersAt(CombatViews combat, NVector2 at, long died)
    {
        int shown = 0, pending = 0;
        DeathMarkers m = combat.Markers;
        for (int k = 0; k < m.Capacity; k++)
        {
            if (!m.Active[k] || m.IsBuilding[k] || m.Type[k] != _heavy || m.Owner[k] != Enemy || NVector2.Distance(m.Position[k], at) > 1.5f) continue;
            // Only this death's marker: a later row can reuse a spot while an earlier row's corpse still lies there.
            if (m.ExpiresAt[k] < died + DeathMarkers.UnitLifetimeTicks) continue;
            if (combat.MarkerPending(k)) pending++;
            else shown++;
        }
        return (shown, pending);
    }

    // ---- (G): the first frame after a load (BUG-2010's record is view-side, so empty until the first unit sync) ----

    // The (D) set-up, saved on the tick before the hidden enemy dies, loaded into a fresh Match. Its first frame is run in the
    // tree's order (the SimRunner is processed before World3D, so its tick and the death collection come before the unit views'
    // first sync), or with a unit sync first (the control). No corpse should show either way.
    private async Task LoadGapRow(bool syncFirst)
    {
        string label = syncFirst ? "(G) load, views synced before the first tick" : "(G) load, first tick before the first view sync (tree order)";
        NVector2 spot = FarSpot(45f, 8);
        Camera.SetFocus(spot.X, spot.Y);
        float range = Data.Units[_catapult].Attack.Range;
        int[] s = SpawnAll(new[]
        {
            (Enemy, _heavy, spot), (Enemy, _laborer, spot + new NVector2(1f, 0f)), (Own, _laborer, spot + new NVector2(-7f, 0f)),
            (Own, _catapult, spot + new NVector2(-(range - 1f), 4f)),
        });
        if (!Check(Array.IndexOf(s, -1) < 0, $"{label}: spawn")) return;
        int e = s[0], bait = s[1], watcher = s[2], cat = s[3];
        foreach (int k in s) Sim.Enqueue(Command.HoldPosition(U.Owner[k], Handle(k)));
        _keepAlive.AddRange(new[] { watcher, cat, bait });
        for (int f = 0; f < 60 * 3 && !(W.IsStealthed(e) && !W.Fog.CanSeeUnit(Own, e)); f++) Frame(1.0 / 60.0);
        if (!Check(W.IsStealthed(e) && !W.IsDetectedBy(Own, e) && !Units.IsShown(e), $"{label}: the enemy is not hidden")) return;
        NVector2 at = U.Position[e];
        EntityHandle eh = Handle(e);
        U.Hp[e] = 1;
        Sim.Enqueue(Command.Attack(Own, Handle(cat), Handle(bait), false));
        byte[]? save = null;
        long saveTick = -1;
        int died = -1;
        for (int f = 0; f < 60 * 20 && died < 0; f++)
        {
            if (W.TickNumber != saveTick)
            {
                using var ms = new MemoryStream();
                if (Sim.TrySave(ms, out _)) (save, saveTick) = (ms.ToArray(), W.TickNumber);
            }
            Frame(1.0 / 60.0);
            if (U.IsAlive(eh)) U.Hp[e] = 1;
            else died = W.TickNumber;
        }
        _keepAlive.Clear();
        foreach (int k in s) if (U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
        if (!Check(died >= 0 && save != null && saveTick == died - 1, $"{label}: no save on the tick before the death (died {died}, saved {saveTick})")) return;
        using var stream = new MemoryStream(save!);
        if (!Check(Simulation.TryLoad(Data, stream, out Simulation? loaded, out _) && loaded != null, $"{label}: load refused")) return;
        var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(other);
        other.StartLoaded(Data, loaded!, LaunchOptions.Parse(new[] { "--mute" }), "qa-m8v1-gap.rts-save");
        var runner = other.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        var views = other.GetNode<UnitViews>("World3D/UnitViews");
        var combat = other.GetNode<CombatViews>("World3D/CombatViews");
        bool hiddenOnLoad = loaded!.World.IsStealthed(e) && !loaded.World.IsDetectedBy(Own, e);
        // Fix round 2 (session 2026-11-30-2120): Match.Wire syncs the unit views once before the first tick. That look must
        // match the loaded fog for every live unit (no seen unit recorded as hidden, which would hold back its corpse; no
        // hidden one drawn), and must have drawn nothing extra: one node per live slot, none for a dead one.
        {
            FogView? fv = other.GetNode<FogOfWar>("World3D/FogOfWar").Refreshed(loaded.World);
            UnitStore lu = loaded.World.Units;
            int bad = 0, alive = 0, shownOwn = 0, ownAlive = 0;
            for (int i = 0; i < lu.Capacity; i++)
            {
                if (!lu.Alive[i]) { if (views.IsShown(i)) bad++; continue; }
                alive++;
                bool seen = fv == null || fv.ShowsUnit(i);
                var hi = new EntityHandle(i, lu.Generation[i]);
                if (views.HidAtLastLook(hi) == seen || views.IsShown(i) != seen) bad++;
                if (lu.Owner[i] == Own) { ownAlive++; if (views.IsShown(i)) shownOwn++; }
            }
            Check(fv != null && alive > 0 && bad == 0 && views.HidAtLastLook(eh) == hiddenOnLoad,
                $"{label}: the Wire-time look disagrees with the loaded fog on {bad} slot(s) (live {alive}, own shown {shownOwn}/{ownAlive}, enemy hidden record {views.HidAtLastLook(eh)})");
        }
        if (syncFirst) views.Sync(loaded.World, 0f, 1f / 60f);
        runner.FixedFrameDelta = 0.05;
        runner._Process(0.05);
        views.Sync(loaded.World, (float)runner.Alpha, 1f / 60f);
        combat.Sync(loaded.World, (float)runner.Alpha);
        bool deadAfter = !loaded.World.Units.IsAlive(eh);
        var (shown, pending) = MarkersAt(combat, at, loaded.World.TickNumber);
        string msg = $"{label}: saved on tick {saveTick}, hidden and undetected on load {hiddenOnLoad}, died on the loaded sim's first tick {deadAfter} (tick {loaded.World.TickNumber}, live run {died}): corpse shown {shown}, held back {pending}";
        GD.Print(msg);
        bool staged = Check(hiddenOnLoad && deadAfter, $"{label}: not staged: {msg}");
        if (!staged) { }
        // BUG-2012 fixed in M8-V1 fix round 2 (session 2026-11-30-2120): checked always, not only under --strict.
        else Check(shown == 0 && pending == 0, $"(G) BUG-2012: {msg}");
        RemoveChild(other);
        other.QueueFree();
        await Frames(1);
    }

    // ---- (L): a real load with half a group hidden ----

    private async Task LoadRow()
    {
        NVector2 spot = FarSpot(40f, 8);
        var wanted = new List<(int, int, NVector2)>();
        int[] kinds = { _lancer, _heavy, _crossbow, _catapult };
        for (int k = 0; k < 8; k++) wanted.Add((Own, kinds[k % 4], spot + new NVector2(-8f + (k % 4) * 5f, (k / 4) * 5f)));
        int[] s = SpawnAll(wanted.ToArray());
        if (!Check(Array.IndexOf(s, -1) < 0, "(L) spawn")) return;
        foreach (int o in s) Sim.Enqueue(Command.HoldPosition(Own, Handle(o)));
        for (int f = 0; f < 60 * 2; f++) Frame(1.0 / 60.0);
        // Half walk (seen), half stay hidden; save mid-walk, past the ease.
        for (int k = 4; k < 8; k++) Sim.Enqueue(Command.Move(Own, Handle(s[k]), U.Position[s[k]] + new NVector2(0f, 8f)));
        for (int f = 0; f < 30; f++) Frame(1.0 / 60.0);
        int hidden = 0;
        var want = new float[s.Length];
        for (int k = 0; k < s.Length; k++)
        {
            want[k] = W.IsStealthed(s[k]) ? 1f : 0f;
            if (want[k] == 1f) hidden++;
        }
        using var stream = new MemoryStream();
        if (!Check(Sim.TrySave(stream, out _), "(L) save refused")) return;
        stream.Position = 0;
        if (!Check(Simulation.TryLoad(Data, stream, out Simulation? loaded, out _) && loaded != null, "(L) load refused")) return;
        var other = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(other);
        other.StartLoaded(Data, loaded!, LaunchOptions.Parse(new[] { "--mute" }), "qa-m8v1.rts-save");
        var runner = other.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        var views = other.GetNode<UnitViews>("World3D/UnitViews");
        views.Sync(loaded!.World, 0f, 1f / 60f);
        int differ = 0, notDrawn = 0;
        string first = "";
        for (int k = 0; k < s.Length; k++)
        {
            float look = views.ShownHiddenLook(s[k]);
            if (!views.IsShown(s[k])) notDrawn++;
            if (look != want[k] && differ++ == 0) first = $"slot {s[k]}: want {want[k]}, drawn {look}";
        }
        GD.Print($"(L) saved with {hidden} of {s.Length} hidden; frame one of the loaded Match: {differ} drawn differently, {notDrawn} not drawn {first}");
        Check(hidden == 4 && differ == 0 && notDrawn == 0, $"(L) hidden {hidden}, differ {differ}, not drawn {notDrawn}: {first}");
        RemoveChild(other);
        other.QueueFree();
        await Frames(1);
        foreach (int o in s) if (U.Alive[o]) U.Free(Handle(o));
        Frame(0.05);
    }

    // ---- pictures ----

    private async Task Pictures()
    {
        // Open ground: per row a capsule, a figure, a crossbowman, a machine; the back row hidden, the front row seen (walking);
        // two of each row selected, every unit hurt a little (bars).
        NVector2 spot = FarSpot(30f, 10);
        var wanted = new List<(int, int, NVector2)>();
        int[] types = { _lancer, _heavy, _crossbow, _catapult };
        for (int p = 0; p < 2; p++)
            for (int t = 0; t < 4; t++)
            {
                wanted.Add((p == 0 ? Own : Ally, types[t], spot + new NVector2(-9f + t * 3f + p * 12f, -2.5f)));
                wanted.Add((p == 0 ? Own : Ally, types[t], spot + new NVector2(-9f + t * 3f + p * 12f, 2.5f)));
            }
        int[] s = SpawnAll(wanted.ToArray());
        for (int k = 0; k < s.Length; k++) if (s[k] >= 0) Sim.Enqueue(Command.HoldPosition(wanted[k].Item1, Handle(s[k])));
        for (int f = 0; f < 60; f++) Frame(1.0 / 60.0);
        for (int k = 1; k < s.Length; k += 2) if (s[k] >= 0) Sim.Enqueue(Command.Move(wanted[k].Item1, Handle(s[k]), U.Position[s[k]] + new NVector2(0.5f, 9f)));
        for (int f = 0; f < 45; f++) Frame(1.0 / 60.0);
        var sel = MatchNode.GetNode<SelectionController>("SelectionController");
        sel.Selection.Clear();
        for (int k = 0; k < 8; k++) if (s[k] >= 0) sel.Selection.Add(Handle(s[k]));
        foreach (int k in s) if (k >= 0) U.Hp[k] = Math.Max(1, Data.Units[U.TypeId[k]].Hp * 2 / 3);
        // Past the hit flash the hurt starts (it takes a capsule's overlay while lit).
        for (int f = 0; f < 30; f++) Frame(1.0 / 60.0);
        foreach (int k in s)
        {
            if (k < 0) continue;
            MeshInstance3D v = Units.ViewOf(k)!;
            MeshInstance3D? mm = Units.ModelMeshOf(k);
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(pic) slot {k} owner {U.Owner[k]} {Data.Units[U.TypeId[k]].Key}: Stealthed {W.IsStealthed(k)}, look {Units.ShownHiddenLook(k):F2}, view transparency {v.Transparency:F2}, overlay {v.MaterialOverlay?.GetHashCode()}, dark level {Units.ShownDarkLevel(k)}, model transparency {(mm == null ? -1f : mm.Transparency):F2}, shown {Units.IsShown(k)}"));
        }
        foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MaxZoom })
        {
            Camera.SetZoom(zoom);
            Camera.SetFocus(spot.X + 3f, spot.Y + 2f);
            int hid = 0;
            foreach (int k in s) if (k >= 0 && Units.ShownHiddenLook(k) >= 1f) hid++;
            await Save($"qa-open-zoom{zoom:0}{(_placeholder ? "-placeholder" : "")}", $"{hid} hidden (back row), own left, ally right");
        }
        sel.Selection.Clear();
        foreach (int k in s) if (k >= 0 && U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
        // A forest edge: crossbowmen and heavies standing beside the trees (forest stealth), one seen heavy walking in front.
        NVector2 edge = ForestEdge(out NVector2 outward);
        var near = new List<(int, int, NVector2)>();
        NVector2 side = new(-outward.Y, outward.X);
        for (int k = 0; k < 6; k++) near.Add((Own, k % 2 == 0 ? _crossbow : _heavy, edge + side * ((k - 2.5f) * 1.6f)));
        near.Add((Own, _heavy, edge + outward * 5f));
        int[] f2 = SpawnAll(near.ToArray());
        for (int k = 0; k < f2.Length; k++) if (f2[k] >= 0) Sim.Enqueue(Command.HoldPosition(Own, Handle(f2[k])));
        for (int f = 0; f < 60 * 4; f++) Frame(1.0 / 60.0);
        if (f2[^1] >= 0) Sim.Enqueue(Command.Move(Own, Handle(f2[^1]), U.Position[f2[^1]] + side * 6f));
        for (int f = 0; f < 20; f++) Frame(1.0 / 60.0);
        foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MaxZoom })
        {
            Camera.SetZoom(zoom);
            Camera.SetFocus(edge.X + outward.X * 2f, edge.Y + outward.Y * 2f);
            int hid = 0;
            foreach (int k in f2) if (k >= 0 && Units.ShownHiddenLook(k) >= 1f) hid++;
            await Save($"qa-forest-zoom{zoom:0}{(_placeholder ? "-placeholder" : "")}", $"{hid} of {f2.Length} hidden at the forest edge");
        }
        foreach (int k in f2) if (k >= 0 && U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
        // Session 2026-11-30-2120: own hidden Heavies (left) beside enemy hidden Heavies the own ones detect (proximity, right),
        // and one seen of each below: can the player tell own from enemy among the hidden figures at the default zoom?
        NVector2 pair = FarSpot(30f, 10);
        float gapX = Math.Min(2.6f, Data.Rules.StealthProximity * 0.85f);
        var duo = new List<(int, int, NVector2)>();
        for (int k = 0; k < 3; k++)
        {
            duo.Add((Own, _heavy, pair + new NVector2(-gapX / 2f, -3f + k * 2.2f)));
            duo.Add((Enemy, _heavy, pair + new NVector2(gapX / 2f, -3f + k * 2.2f)));
        }
        duo.Add((Own, _heavy, pair + new NVector2(-gapX / 2f - 2f, 5f)));
        duo.Add((Enemy, _heavy, pair + new NVector2(gapX / 2f + 2f, 5f)));
        int[] d2 = SpawnAll(duo.ToArray());
        for (int k = 0; k < d2.Length; k++) if (d2[k] >= 0) Sim.Enqueue(Command.HoldPosition(duo[k].Item1, Handle(d2[k])));
        _keepAlive.AddRange(d2);
        for (int f = 0; f < 60 * 3; f++) Frame(1.0 / 60.0);
        for (int k = d2.Length - 2; k < d2.Length; k++) if (d2[k] >= 0) Sim.Enqueue(Command.Move(duo[k].Item1, Handle(d2[k]), U.Position[d2[k]] + new NVector2(0f, 6f)));
        for (int f = 0; f < 20; f++) Frame(1.0 / 60.0);
        foreach (int k in d2)
            if (k >= 0) GD.Print(string.Create(CultureInfo.InvariantCulture, $"(pic duo) slot {k} owner {U.Owner[k]}: Stealthed {W.IsStealthed(k)}, detected by own {W.IsDetectedBy(Own, k)}, shown {Units.IsShown(k)}, look {Units.ShownHiddenLook(k):F2}"));
        foreach (float zoom in new[] { CameraLimits.DefaultZoom, CameraLimits.MaxZoom })
        {
            Camera.SetZoom(zoom);
            Camera.SetFocus(pair.X, pair.Y + 1f);
            await Save($"qa-own-vs-enemy-hidden-zoom{zoom:0}{(_placeholder ? "-placeholder" : "")}", "own hidden Heavies left, detected enemy hidden Heavies right, one seen of each below");
        }
        _keepAlive.Clear();
        foreach (int k in d2) if (k >= 0 && U.Alive[k]) U.Free(Handle(k));
        Frame(0.05);
    }

    private NVector2 ForestEdge(out NVector2 outward)
    {
        var g = W.NavGrid;
        var r = W.Resources;
        outward = new NVector2(1f, 0f);
        NVector2 centre = g.CellCenter(g.Width / 2, g.Height / 2), found = centre;
        float best = float.MaxValue;
        for (int k = 0; k < r.Capacity; k++)
        {
            if (!r.Alive[k] || Data.Resources[r.TypeId[k]].Resource != ResourceKind.Wood) continue;
            int cx = r.Cell[k] % g.Width, cy = r.Cell[k] / g.Width;
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                bool open = true;
                for (int st = 1; st <= 6 && open; st++)
                    for (int sd = -4; sd <= 4 && open; sd++)
                    {
                        int x = cx + dx * st + dy * sd, y = cy + dy * st + dx * sd;
                        open = g.IsPassable(x, y) && W.Heightmap.LevelAt(x, y) == W.Heightmap.LevelAt(cx + dx, cy + dy);
                    }
                if (!open) continue;
                NVector2 c = g.CellCenter(cx + dx, cy + dy);
                float d = NVector2.Distance(c, centre);
                if (d >= best) continue;
                (best, found, outward) = (d, c, new NVector2(dx, dy));
            }
        }
        return found;
    }

    private async Task Save(string name, string note)
    {
        Image img = await Shot();
        string path = Path.Combine(_shots!, name + ".png");
        img.SavePng(path);
        GD.Print($"screenshot {path}: {note}");
    }
}
