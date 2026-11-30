using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// QA M6-V36 (2026-11-29-2217): attacks on BUG-1984's cure (the Catapult's arm on a windup that fires nothing) and the Ram's
/// log, through the real runner and views, beyond the developer's <c>NoShotArmTest</c> and <c>RamLogTest</c>.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM6V36Test.tscn</c>; prints "QA M6-V36
/// PASS" or FAIL lines. Rows:
/// <list type="bullet">
/// <item>(T) a tower's shot on the same tick as a Catapult's empty windup, the tower in the building slot with the Catapult's
/// unit index and generation (both stores start at generation 1): the view must match the attacker's kind, not only its
/// handle. Expect the note NoShot and the stone never hidden. Open as BUG-1988: printed "QA M6-V36 KNOWN BUG-1988", a failure
/// only with <c>-- --strict</c>.</item>
/// <item>(D) the target freed on the windup's last tick (gone on the release tick), (O) a Stop that applies on the release tick:
/// no shot, the stone never hidden, the arm at rest within 10 ticks; at speeds 1, 2 and 4.</item>
/// <item>(E) the target moved on the windup's last tick to distances across the minimum range and across range + grace, at
/// speeds 1 and 4: whatever the sim does, the view agrees with it (a shot: noted Fired and the stone hidden; none: the stone
/// never hidden and the arm at rest within 10 ticks).</item>
/// <item>(P) a pooled slot: a Ram freed mid-swing, its slot taken by another Ram (the log at rest), by a figure (no log, no
/// swing), then by a Catapult (the arm at rest, the stone in the bucket).</item>
/// <item>(B) 200 Rams battering: the three views' frame time and allocation (the runner's tick, with the views' tick hooks,
/// timed apart), against the same Rams idle.</item>
/// </list>
/// </remarks>
public partial class QaM6V36Test : MachineSceneBase
{
    private const string Tag = "QA M6-V36";
    private AttackDef _attack = null!;
    private bool _strict;

    private enum Force { None, MoveTo, FreeTarget, Stop }

    private Force _force;
    private int _slot = -1, _dummy = -1, _release = -1;
    private NVector2 _to;
    // Units kept alive by topping their hit points up after every tick (test scaffolding, as the developer's moved dummies).
    private readonly List<int> _keepAlive = new();
    // (T): the bait the tower shoots, teleported in on `_baitAt`, out on `_baitOutAt`.
    private int _bait = -1, _baitAt = -1, _baitOutAt = -1;
    private NVector2 _baitIn, _baitOut;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        _strict = Array.IndexOf(OS.GetCmdlineUserArgs(), "--strict") >= 0;
        var watch = Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            if (Check(Swinger >= 0 && Still >= 0, "want a machine with a swing and one without"))
            {
                _attack = Data.Units[Swinger].Attack;
                StartMatch(fog: false, drive: true);
                Runner.Ticked += OnTick;
                TowerRow();
                foreach (double speed in new[] { 1.0, 2.0, 4.0 })
                {
                    CaseRow("(D) target freed before the release tick", Force.FreeTarget, 0f, speed, 1.0 / 60.0);
                    CaseRow("(O) Stop applied on the release tick", Force.Stop, 0f, speed, 1.0 / 60.0);
                }
                CaseRow("(D) target freed, 144 fps", Force.FreeTarget, 0f, 4.0, 1.0 / 144.0);
                CaseRow("(O) Stop, 0.3 s frames", Force.Stop, 0f, 1.0, 0.3);
                EdgeRows();
                PoolRow();
                BenchRow();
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

    private void Frame(double dt)
    {
        Runner.FixedFrameDelta = dt;
        Runner._Process(dt);
        Units._Process(dt);
        Combat._Process(dt);
        Shots._Process(dt);
    }

    // A row for an open bug: prints "QA M6-V36 KNOWN BUG-nnnn (open)" and fails only with -- --strict.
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

    private void OnTick(Simulation sim)
    {
        foreach (int k in _keepAlive)
            if (U.Alive[k]) U.Hp[k] = Data.Units[U.TypeId[k]].Hp;
        if (_bait >= 0 && U.Alive[_bait])
        {
            if (W.TickNumber == _baitAt) U.Position[_bait] = U.PrevPosition[_bait] = _baitIn;
            if (W.TickNumber == _baitOutAt) U.Position[_bait] = U.PrevPosition[_bait] = _baitOut;
        }
        // A command enqueued now applies on the tick after next (Enqueue stamps TickNumber + 1, and the next tick runs with the
        // current TickNumber): a Stop meant for the release tick goes in one tick earlier, at windup 2.
        int lead = _force == Force.Stop ? 2 : 1;
        if (_force == Force.None || _slot < 0 || !U.Alive[_slot] || _release >= 0 || U.WindupTicks[_slot] != lead) return;
        _release = W.TickNumber + lead;
        switch (_force)
        {
            case Force.MoveTo:
                if (_dummy >= 0 && U.Alive[_dummy]) U.Position[_dummy] = U.PrevPosition[_dummy] = _to;
                break;
            case Force.FreeTarget:
                if (_dummy >= 0 && U.Alive[_dummy]) U.Free(Handle(_dummy));
                break;
            case Force.Stop:
                Sim.Enqueue(Command.Stop(0, Handle(_slot)));
                break;
        }
    }

    private int Dummy(int player, NVector2 at)
    {
        int d = Spawn(player, Still, at);
        Sim.Enqueue(Command.HoldPosition(player, Handle(d)));
        return d;
    }

    private NVector2 FarSpot(float far, int reach)
    {
        for (int skip = 0; skip < 4000; skip += 7)
        {
            NVector2 p = FlatSpot(skip, reach);
            bool ok = true;
            for (int i = 0; i < U.Capacity && ok; i++)
                if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
            for (int i = 0; i < W.Buildings.Capacity && ok; i++)
                if (W.Buildings.Alive[i]) ok = NVector2.Distance(W.NavGrid.CellCenter(W.Buildings.Cell[i] % W.NavGrid.Width, W.Buildings.Cell[i] / W.NavGrid.Width), p) > far;
            if (ok) return p;
        }
        return FlatSpot(0, reach);
    }

    // New shots on the last tick (still at their launch point): by unit `slot` itself, and by any building.
    private (int Unit, int Building, int BuildingAliasing) NewShots(int slot)
    {
        int unit = 0, building = 0, alias = 0;
        ProjectileStore p = W.Projectiles;
        var self = Handle(slot);
        for (int k = 0; k < p.Capacity; k++)
        {
            if (!p.Alive[k] || p.Position[k] != p.PrevPosition[k]) continue;
            ShotEnds e = ShotEnds.Of(p, k);
            if (e.AttackerIsBuilding)
            {
                building++;
                if (e.Attacker == self) alias++;
            }
            else if (e.Attacker == self) unit++;
        }
        return (unit, building, alias);
    }

    private int UnitShotsInAir(int slot)
    {
        int n = 0;
        ProjectileStore p = W.Projectiles;
        var self = Handle(slot);
        for (int k = 0; k < p.Capacity; k++)
        {
            if (!p.Alive[k]) continue;
            ShotEnds e = ShotEnds.Of(p, k);
            if (!e.AttackerIsBuilding && e.Attacker == self) n++;
        }
        return n;
    }

    private int CooldownEnd => _release + _attack.CooldownTicks - _attack.WindupTicks;

    // ---- (T) ----

    private int TowerType(int player)
    {
        int faction = W.Config.Seats[player].Faction;
        for (int b = 0; b < Data.Buildings.Length; b++)
            if (Data.Buildings[b].Faction == faction && Data.Buildings[b].Attack is AttackDef a && a.ProjectileTypeId >= 0) return b;
        return -1;
    }

    private void TowerRow()
    {
        // The second player keeps a unit (unit slot 0) so its buildings never leave it defeated; a first building (slot 0) so
        // the tower takes building slot 1, as the Catapult takes unit slot 1: the same index, both at generation 1.
        int keeper = Dummy(1, FarSpot(80f, 6));
        int filler = TargetBuilding(1, FarSpot(60f, 10));
        GD.Print($"(T) keeper in unit slot {keeper}, a first building in slot {filler}");
        int towerType = TowerType(1);
        if (!Check(towerType >= 0, "(T) no building type that shoots")) return;
        AttackDef towerAttack = Data.Buildings[towerType].Attack!;
        NVector2 spot = FarSpot(60f, 14);
        BuildingDef def = Data.Buildings[towerType];
        NVector2 anchor = spot - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
        Sim.Enqueue(Command.SpawnBuilding(1, towerType, anchor));
        Tick();
        Tick();
        int tower = -1;
        for (int i = 0; i < W.Buildings.Capacity && tower < 0; i++) if (W.Buildings.Alive[i] && W.Buildings.TypeId[i] == towerType) tower = i;
        if (!Check(tower >= 0, $"(T) the tower {def.Key} was not placed")) return;
        // The Catapult far from the tower (out of its reach), its dummy (the second player's, held) 12 m to its west.
        NVector2 cspot = FarSpot(towerAttack.Range + 20f, 14);
        int c = Spawn(0, Swinger, cspot);
        bool aliased = c == tower && U.Generation[c] == W.Buildings.Generation[tower];
        GD.Print($"(T) tower {def.Key} in building slot {tower} gen {W.Buildings.Generation[tower]}; the Catapult in unit slot {c} gen {(c >= 0 ? U.Generation[c] : -1)}: handles alias {aliased}");
        if (!Check(c >= 0, "(T) no Catapult")) return;
        int d = Dummy(1, cspot + new NVector2(-12f, 0f));
        // The bait: a first-player unit the tower shoots when it is put inside its range; kept out of reach otherwise.
        _baitOut = FarSpot(towerAttack.Range + 20f, 4);
        _baitIn = spot + new NVector2(0f, Math.Min(towerAttack.Range - 4f, 10f));
        _bait = Dummy(0, _baitOut);
        _keepAlive.AddRange(new[] { c, d, _bait });
        // The tower's latency: bait in on tick t, the tower's shot on t + L (staggered scans: re-measured on each try).
        int latency = -1;
        {
            _baitAt = W.TickNumber + 1;
            _baitOutAt = -1;
            int fired = -1;
            for (int f = 0; f < 60 * 10 && fired < 0; f++)
            {
                int before = W.TickNumber;
                Frame(1.0 / 60.0);
                if (W.TickNumber != before && NewShots(c).Building > 0) fired = W.TickNumber;
            }
            latency = fired - _baitAt;
            _baitOutAt = W.TickNumber + 1;
            for (int f = 0; f < 6; f++) Frame(1.0 / 60.0);
        }
        GD.Print($"(T) the tower shoots {latency} ticks after the bait comes into its range");
        if (!Check(latency > 0, "(T) the tower never shot the bait")) return;
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        bool hit = false;
        for (int attempt = 0; attempt < 8 && !hit; attempt++)
        {
            // A natural release first (the Catapult fires at its dummy), then the next release is that + its cooldown.
            int natural = -1;
            for (int f = 0; f < 60 * 20 && natural < 0; f++)
            {
                int before = W.TickNumber;
                Frame(1.0 / 60.0);
                if (W.TickNumber != before && NewShots(c).Unit > 0) natural = W.TickNumber;
            }
            if (!Check(natural >= 0, "(T) the Catapult never fired at its dummy")) return;
            int next = natural + _attack.CooldownTicks;
            _baitAt = next - latency;
            _baitOutAt = next + 2;
            (_slot, _dummy, _to, _release, _force) = (c, d, U.Position[c] + new NVector2(-3f, 0f), -1, Force.MoveTo);
            int towerTick = -1, aliasShots = 0, catShots = 0, hidden = 0, lastAway = -1;
            var note = UnitViews.SwingNote.None;
            for (int f = 0; f < 60 * 20; f++)
            {
                int before = W.TickNumber;
                Frame(1.0 / 60.0);
                if (W.TickNumber != before)
                {
                    var n = NewShots(c);
                    if (n.Building > 0 && towerTick < 0 && W.TickNumber >= _baitAt) towerTick = W.TickNumber;
                    if (_release >= 0 && W.TickNumber == _release) { aliasShots = n.BuildingAliasing; catShots = n.Unit; }
                }
                if (_release < 0 || W.TickNumber < _release) continue;
                if (W.TickNumber >= CooldownEnd - 2) break;
                if (note == UnitViews.SwingNote.None) note = Units.NoteOf(W, c);
                if (Units.ShotHidden(c)) hidden++;
                if (Units.ShownSwing(c) > 0f) lastAway = W.TickNumber - _release;
            }
            _force = Force.None;
            hit = towerTick == _release && _release >= 0;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(T) try {attempt}: Catapult release tick {_release} (predicted {next}), tower shot on {towerTick}; on the release tick the Catapult's own new shots {catShots}, the tower's with the Catapult's handle {aliasShots}; noted {note}, stone hidden on {hidden} frames, arm last away {lastAway} ticks after the release"));
            if (hit)
            {
                Check(catShots == 0, $"(T) the Catapult fired on its forced empty release tick ({catShots} shots)");
                Known(note == UnitViews.SwingNote.NoShot && hidden == 0 && lastAway < 10, "BUG-1988",
                    $"(T) a tower's shot on the Catapult's empty release tick (handles alias {aliased}, aliasing shots {aliasShots}): noted {note}, stone hidden on {hidden} frames, arm last away {lastAway} ticks after the release (want NoShot, 0, < 10)");
            }
            else if (towerTick >= 0 && _baitAt >= 0)
            {
                latency = towerTick - _baitAt; // staggered scan: try again with what was seen
            }
            // Back to a natural cycle: the dummy 12 m off again, the Catapult re-ordered.
            U.Position[d] = U.PrevPosition[d] = U.Position[c] + new NVector2(-12f, 0f);
            Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        }
        Check(hit, "(T) could not line a tower shot up with the Catapult's release tick in 8 tries");
        _keepAlive.Clear();
        _bait = _baitAt = _baitOutAt = -1;
        Free(c);
        Free(d);
        foreach (int k in new[] { _bait }) if (k >= 0) Free(k);
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && U.Owner[i] == 0 && U.TypeId[i] == Still) Free(i);
    }

    // ---- (D) and (O) ----

    private record struct CaseResult(bool Forced, int Shots, int Hidden, int LastAway, int Frames, UnitViews.SwingNote Note);

    private CaseResult RunCase(Force force, float to, double speed, double dt)
    {
        NVector2 spot = FarSpot(60f, 12);
        int c = Spawn(0, Swinger, spot);
        int d = Dummy(1, spot + new NVector2(-12f, 0f));
        (_slot, _dummy, _to, _release, _force) = (c, d, spot + new NVector2(-to, 0f), -1, force);
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        Runner.GameSpeed = speed;
        int shots = 0, hidden = 0, lastAway = -1, frames = 0;
        var note = UnitViews.SwingNote.None;
        for (int f = 0; f < 20000; f++)
        {
            int before = W.TickNumber;
            Frame(dt);
            if (_release < 0 || W.TickNumber < _release) continue;
            if (W.TickNumber >= CooldownEnd - 1) break;
            frames++;
            if (W.TickNumber != before) shots += NewShots(c).Unit;
            if (note == UnitViews.SwingNote.None) note = Units.NoteOf(W, c);
            if (Units.ShotHidden(c)) hidden++;
            if (Units.ShownSwing(c) > 0f) lastAway = W.TickNumber - _release;
        }
        Runner.GameSpeed = 1.0;
        bool forced = _release >= 0;
        _force = Force.None;
        Free(c);
        if (U.Alive[d]) Free(d);
        return new CaseResult(forced, shots, hidden, lastAway, frames, note);
    }

    private void CaseRow(string label, Force force, float to, double speed, double dt)
    {
        CaseResult r = RunCase(force, to, speed, dt);
        string how = string.Create(CultureInfo.InvariantCulture, $"x{speed:0} {1.0 / dt:0} fps");
        GD.Print($"{label}, {how}: release tick {_release}, noted {r.Note}, shots {r.Shots}, {r.Frames} frames: stone hidden on {r.Hidden}, arm last away {r.LastAway} ticks after the release");
        Check(r.Forced && r.Shots == 0 && r.Hidden == 0 && r.LastAway < 10 && r.Frames > 0, $"{label}, {how}: forced {r.Forced}, shots {r.Shots}, hidden {r.Hidden}, last away {r.LastAway}, note {r.Note}");
    }

    // ---- (E) ----

    private void EdgeRows()
    {
        var distances = new List<float>();
        for (float x = Math.Max(0.5f, _attack.MinRange - 3f); x <= _attack.MinRange + 3f; x += 0.5f) distances.Add(x);
        for (float x = _attack.Range - 1f; x <= _attack.Range + 5f; x += 0.5f) distances.Add(x);
        int fired = 0, empty = 0, bad = 0;
        foreach (double speed in new[] { 1.0, 4.0 })
            foreach (float to in distances)
            {
                CaseResult r = RunCase(Force.MoveTo, to, speed, 1.0 / 60.0);
                bool ok;
                if (r.Shots > 0)
                {
                    fired++;
                    ok = r.Note == UnitViews.SwingNote.Fired && r.Hidden > 0;
                }
                else
                {
                    empty++;
                    ok = r.Note != UnitViews.SwingNote.Fired && r.Hidden == 0 && r.LastAway < 10;
                }
                if (!ok)
                {
                    bad++;
                    GD.Print(string.Create(CultureInfo.InvariantCulture, $"(E) x{speed:0} moved to {to:F1} m: shots {r.Shots}, noted {r.Note}, stone hidden on {r.Hidden} frames, arm last away {r.LastAway}"));
                }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(E) the target moved on the windup's last tick to {distances.Count} distances ({_attack.MinRange - 3f:F1}..{_attack.MinRange + 3f:F1} m and {_attack.Range - 1f:F1}..{_attack.Range + 5f:F1} m, centre to centre) at x1 and x4: {fired} fired, {empty} empty, {bad} where the view disagrees with the sim"));
        Check(bad == 0 && fired > 0 && empty > 0, $"(E) {bad} cases where the view disagrees with the sim ({fired} fired, {empty} empty)");
    }

    // ---- (P) ----

    private int TargetBuilding(int player, NVector2 centre)
    {
        int faction = W.Config.Seats[player].Faction;
        var types = new List<int>();
        for (int b = 0; b < Data.Buildings.Length; b++) if (Data.Buildings[b].Faction == faction && Data.Buildings[b].Hp > 0) types.Add(b);
        types.Sort((x, y) => Data.Buildings[y].Hp.CompareTo(Data.Buildings[x].Hp));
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
        }
        return -1;
    }

    private EntityHandle BuildingHandle(int slot) => new(slot, W.Buildings.Generation[slot]);

    private float HalfWidth(int b) => Data.Buildings[W.Buildings.TypeId[b]].FootprintWidth * Rts.Sim.Map.MapConstants.CellSize / 2f;

    private void PoolRow()
    {
        UnitModels models = Units.Models!;
        UnitModels.Parts ram = models.PartsOf(Still)!, cat = models.PartsOf(Swinger)!;
        int figure = -1;
        for (int t = 0; t < Data.Units.Length && figure < 0; t++) if (models.Has(t) && !models.IsRigid(t)) figure = t;
        int keeper = Dummy(1, FarSpot(80f, 6));
        NVector2 spot = FarSpot(40f, 10);
        int b = TargetBuilding(1, spot);
        if (!Check(b >= 0 && figure >= 0, $"(P) building {b}, figure type {figure}")) return;
        NVector2 at = spot + new NVector2(HalfWidth(b) + 3f, 0f);
        int r = Spawn(0, Still, at);
        Sim.Enqueue(Command.Attack(0, Handle(r), BuildingHandle(b), true));
        float freedAt = -1f;
        for (int f = 0; f < 60 * 20 && freedAt < 0f; f++)
        {
            Frame(1.0 / 60.0);
            float s = Units.ShownSwing(r);
            if (s > 0.2f && s < 0.95f) freedAt = s;
        }
        if (!Check(freedAt > 0f, "(P) the Ram never swung")) return;
        Vector3 logAway = Units.HangNodeOf(r)!.Transform.Origin - ram.HangRest.Origin;
        U.Free(Handle(r));
        Frame(1.0 / 60.0);
        // Another Ram into the same slot (the same type: the slot's model is kept).
        int r2 = Spawn(0, Still, at + new NVector2(4f, 0f));
        Frame(1.0 / 60.0);
        Node3D? log2 = Units.HangNodeOf(r2), ropes2 = Units.RopesNodeOf(r2);
        bool ramRest = log2 != null && log2.Transform.IsEqualApprox(ram.HangPose(0f)) && (ropes2 == null || ropes2.Transform.IsEqualApprox(ram.RopesPose(0f))) && Units.ShownSwing(r2) == 0f;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(P) a Ram freed at share {freedAt:F2} (log {logAway.Length():F3} m from rest) in slot {r}; the next Ram in slot {r2}: log at rest {ramRest}, shown share {Units.ShownSwing(r2):F3}"));
        Check(r2 == r && ramRest, $"(P) Ram -> Ram: slot {r2} vs {r}, at rest {ramRest}");
        U.Free(Handle(r2));
        Frame(1.0 / 60.0);
        int f2 = Spawn(0, figure, at + new NVector2(4f, 0f));
        Frame(1.0 / 60.0);
        bool figOk = Units.HangNodeOf(f2) == null && Units.RopesNodeOf(f2) == null && Units.SwingNodeOf(f2) == null && Units.ShownSwing(f2) == -1f
            && Units.ModelOf(f2)?.FindChild("log", true, false) == null;
        GD.Print($"(P) a figure ({Data.Units[figure].Key}) into slot {f2}: no log, ropes or swing node {figOk}");
        Check(f2 == r && figOk, $"(P) Ram -> figure: slot {f2} vs {r}, clean {figOk}");
        U.Free(Handle(f2));
        Frame(1.0 / 60.0);
        int c = Spawn(0, Swinger, at + new NVector2(4f, 0f));
        Frame(1.0 / 60.0);
        Node3D? arm = Units.SwingNodeOf(c);
        bool catOk = arm != null && arm.Transform.IsEqualApprox(cat.SwingPose(0f)) && Units.ShownSwing(c) == 0f && !Units.ShotHidden(c) && Units.HangNodeOf(c) == null;
        GD.Print($"(P) then a Catapult into slot {c}: arm at rest with its stone, no log {catOk}");
        Check(c == r && catOk, $"(P) figure -> Catapult: slot {c} vs {r}, clean {catOk}");
        U.Free(Handle(c));
        Frame(1.0 / 60.0);
        if (U.Alive[keeper]) Free(keeper);
    }

    // ---- (B) ----

    private void BenchRow()
    {
        var rams = new List<int>();
        int buildings = 0;
        int keeper = Dummy(1, FarSpot(60f, 6));
        _keepAlive.Add(keeper);
        for (int g = 0; g < 40 && rams.Count < 200; g++)
        {
            NVector2 spot = FarSpot(16f, 7);
            int b = TargetBuilding(1, spot);
            if (b < 0) continue;
            buildings++;
            float half = HalfWidth(b);
            for (int k = 0; k < 8 && rams.Count < 200; k++)
            {
                float a = k * MathF.Tau / 8f;
                Sim.Enqueue(Command.SpawnUnit(0, Still, spot + new NVector2(MathF.Cos(a), MathF.Sin(a)) * (half * 1.4f + 2f)));
            }
            Tick();
            Tick();
            for (int i = 0; i < U.Capacity; i++)
                if (U.Alive[i] && U.Owner[i] == 0 && U.TypeId[i] == Still && !rams.Contains(i))
                {
                    rams.Add(i);
                    Sim.Enqueue(Command.Attack(0, Handle(i), BuildingHandle(b), true));
                }
        }
        _keepAlive.AddRange(rams);
        for (int f = 0; f < 120; f++) Frame(1.0 / 60.0);
        (double viewMs, double worstMs, double tickMs, long bytes, long tickBytes, int swinging) Measure(int frames)
        {
            var sw = new Stopwatch();
            var tw = new Stopwatch();
            long b = 0, tb = 0;
            double worst = 0;
            int swing = 0;
            for (int f = 0; f < frames; f++)
            {
                Runner.FixedFrameDelta = 1.0 / 60.0;
                long t0 = GC.GetAllocatedBytesForCurrentThread();
                tw.Start();
                Runner._Process(1.0 / 60.0);
                tw.Stop();
                long t1 = GC.GetAllocatedBytesForCurrentThread();
                tb += t1 - t0;
                double before = sw.Elapsed.TotalMilliseconds;
                sw.Start();
                Units._Process(1.0 / 60.0);
                Combat._Process(1.0 / 60.0);
                Shots._Process(1.0 / 60.0);
                sw.Stop();
                b += GC.GetAllocatedBytesForCurrentThread() - t1;
                worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds - before);
                foreach (int r in rams) if (U.Alive[r] && Units.ShownSwing(r) > 0f) swing++;
            }
            return (sw.Elapsed.TotalMilliseconds / frames, worst, tw.Elapsed.TotalMilliseconds / frames, b, tb, swing);
        }
        var battering = Measure(360);
        foreach (int r in rams) if (U.Alive[r]) Sim.Enqueue(Command.Stop(0, Handle(r)));
        for (int f = 0; f < 60 * 4; f++) Frame(1.0 / 60.0);
        var idle = Measure(360);
        int alive = 0;
        foreach (int r in rams) if (U.Alive[r]) alive++;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(B) {rams.Count} Rams at {buildings} buildings ({alive} alive at the end): battering, the three views {battering.viewMs:F3} ms a frame (worst {battering.worstMs:F3}), allocated {battering.bytes} bytes over 360 frames, {battering.swinging} Ram frames swinging; the runner's tick and hooks {battering.tickMs:F3} ms a frame ({battering.tickBytes} bytes). Idle: views {idle.viewMs:F3} ms (worst {idle.worstMs:F3}), {idle.bytes} bytes, {idle.swinging} swinging; runner {idle.tickMs:F3} ms"));
        Check(rams.Count == 200 && battering.swinging > 200 * 60 && battering.bytes == 0 && idle.bytes == 0,
            $"(B) {rams.Count} Rams, {battering.swinging} swinging frames, {battering.bytes} / {idle.bytes} bytes");
        _keepAlive.Clear();
    }
}
