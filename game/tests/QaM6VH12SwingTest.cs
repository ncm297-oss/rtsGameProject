using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using Rts.Sim;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// QA for M6-VH12 (BUG-1983): a machine's arm and log after a load, read from the sim's saved <c>UnitStore.LastSwing</c>.
/// For the Catapult (the rigid model with a swing) and the Ram (the one with a hang), each way a swing can end
/// (<c>Released</c>: a plain attack; <c>GivenUp</c>: a Stop mid-windup; <c>ReleasedNothing</c>: the target freed between the
/// windup's last tick and the release tick), the match is saved after every tick from the windup's start to two ticks past
/// the cooldown and loaded into a fresh view: the loaded view draws the same share, angle and stone as the live one, the loaded
/// state has the same hash and <c>LastSwing</c>, and the live drawing obeys the rule for that ending (given up: at rest with
/// the stone kept for the whole cooldown; released nothing on the Catapult: the stone never hidden; released: the stone out
/// after the release). Then (S) the machine is freed inside a given-up cooldown and a new one spawned: a reused slot reads no
/// swing. Headless: <c>&amp; $env:GODOT --headless --path game res://tests/QaM6VH12SwingTest.tscn</c>; prints
/// "QA M6-VH12 SWING TEST PASS" or FAIL lines.
/// </summary>
public partial class QaM6VH12SwingTest : MachineSceneBase
{
    private const string Tag = "QA M6-VH12 SWING TEST";
    private enum Ending { Released, GivenUp, Nothing }

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            if (Check(Swinger >= 0 && Still >= 0, "want a machine with a swing and one without"))
            {
                StartMatch(fog: false);
                int row = 0;
                foreach (int type in new[] { Swinger, Still })
                    foreach (Ending e in new[] { Ending.Released, Ending.GivenUp, Ending.Nothing })
                        SweepRow(type, e, row++);
                ReusedSlotRow();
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

    private NVector2 FarSpot(float far, int reach)
    {
        for (int skip = 0; skip < 4000; skip += 7)
        {
            NVector2 p = FlatSpot(skip, reach);
            bool ok = true;
            for (int i = 0; i < U.Capacity && ok; i++)
                if (U.Alive[i]) ok = NVector2.Distance(U.Position[i], p) > far;
            for (int i = 0; i < W.Buildings.Capacity && ok; i++)
                if (W.Buildings.Alive[i])
                {
                    int cell = W.Buildings.Cell[i];
                    ok = NVector2.Distance(W.NavGrid.CellCenter(cell % W.NavGrid.Width, cell / W.NavGrid.Width), p) > far;
                }
            if (ok) return p;
        }
        return FlatSpot(0, reach);
    }

    private void Keep(params int[] slots)
    {
        foreach (int s in slots) if (s >= 0 && U.Alive[s]) U.Hp[s] = W.MaxHp(s);
    }

    private (float Share, float Deg, bool Hidden, Transform3D Hang) Shown(UnitViews v, int slot)
    {
        Node3D? hang = v.HangNodeOf(slot);
        return (v.ShownSwing(slot), v.ShownSwingDegrees(slot), v.ShotHidden(slot), hang?.Transform ?? Transform3D.Identity);
    }

    private static bool Same((float Share, float Deg, bool Hidden, Transform3D Hang) a, (float Share, float Deg, bool Hidden, Transform3D Hang) b)
        => MathF.Abs(a.Share - b.Share) <= 1e-4f && (float.IsNaN(a.Deg) ? float.IsNaN(b.Deg) : MathF.Abs(a.Deg - b.Deg) <= 0.05f)
           && a.Hidden == b.Hidden && a.Hang.IsEqualApprox(b.Hang);

    private (Simulation? Sim, string Error) SaveLoad()
    {
        using var stream = new MemoryStream();
        if (!Sim.TrySave(stream, out var se)) return (null, $"save {se}");
        stream.Position = 0;
        return Simulation.TryLoad(Data, stream, out Simulation? l, out var le) ? (l, "") : (null, $"load {le}");
    }

    private void SweepRow(int type, Ending ending, int row)
    {
        string label = $"{Data.Units[type].Id} {ending}";
        AttackDef attack = Data.Units[type].Attack;
        NVector2 spot = FarSpot(60f, 12);
        bool ranged = attack.ProjectileTypeId >= 0;
        int c = Spawn(0, type, spot);
        // The Catapult throws at a unit 12 m off; the Ram (buildings only) beats on a building of player 1 beside it, player 1
        // also keeping a unit so it is never defeated.
        int d = Spawn(1, Still, spot + new NVector2(ranged ? -12f : 14f, ranged ? 0f : 14f));
        Sim.Enqueue(Command.HoldPosition(1, Handle(d)));
        int b = -1;
        if (!ranged)
        {
            b = FirstBuilding(1, spot + new NVector2(-6f, 0f));
            if (!Check(b >= 0, $"{label}: no building placed")) { Free(c); Free(d); return; }
        }
        EntityHandle h = Handle(c);
        Sim.Enqueue(ranged ? Command.Attack(0, h, Handle(d), false) : Command.Attack(0, h, new EntityHandle(b, W.Buildings.Generation[b]), isBuilding: true));
        int start = -1, end = -1, saves = 0, differ = 0, ruleBad = 0, loadFails = 0;
        SwingEnd seen = SwingEnd.None;
        string first = "", firstRule = "";
        bool hiddenEver = false;
        for (int t = 0; t < 600; t++)
        {
            int before = U.WindupTicks[c];
            // Released nothing: the Catapult's target freed, the Ram stopped, between the windup's last tick and the release tick.
            // (A command enqueued between ticks lands a tick later than a store write: the Ram's Stop goes a tick earlier.)
            if (ending == Ending.Nothing && start >= 0 && end < 0)
            {
                if (ranged && before == 1 && U.Alive[d]) Free(d);
                else if (!ranged && before == 2) Sim.Enqueue(Command.Stop(0, h));
            }
            Tick();
            Keep(c, d);
            if (!U.Alive[c]) { Check(false, $"{label}: the machine died"); break; }
            if (start < 0 && U.WindupTicks[c] > 0) start = W.TickNumber;
            if (start < 0) { Units.Sync(W, 0.5f, 0f); continue; }
            if (ending == Ending.GivenUp && end < 0 && U.WindupTicks[c] == Math.Max(1, attack.WindupTicks / 2))
                Sim.Enqueue(Command.Stop(0, h));
            if (end < 0 && U.WindupTicks[c] == 0) { end = W.TickNumber; seen = U.LastSwing[c]; }
            // The window ends with the cooldown or when the next windup starts (an idle machine takes a target again).
            if (end >= 0 && W.TickNumber > end + 2 && (U.CooldownTicks[c] <= 0 || U.WindupTicks[c] > 0)) break;
            Units.Sync(W, 0.5f, 0f);
            var live = Shown(Units, c);
            hiddenEver |= live.Hidden;
            // The rule for this ending, read on the live drawing inside the cooldown.
            if (end >= 0 && U.WindupTicks[c] == 0 && U.CooldownTicks[c] > 0)
            {
                bool ok = ending switch
                {
                    Ending.GivenUp => live.Share == 0f && !live.Hidden,
                    // The Catapult keeps its stone; the Ram's no-hit blow swings fully as before (docs/04 "Clean-up (M6-VH12)").
                    Ending.Nothing => ranged ? !live.Hidden : true,
                    _ => true,
                };
                if (!ok && ruleBad++ == 0)
                    firstRule = string.Create(CultureInfo.InvariantCulture, $"tick {W.TickNumber} ({W.TickNumber - end} after the end): share {live.Share:F3}, hidden {live.Hidden}, LastSwing {U.LastSwing[c]}");
            }
            (Simulation? loaded, string err) = SaveLoad();
            saves++;
            if (loaded == null) { if (loadFails++ == 0) Failures.Add($"{label}: tick {W.TickNumber}: {err}"); continue; }
            var fresh = new UnitViews();
            AddChild(fresh);
            fresh.Bind(Data, loaded.World.Units.Capacity, MatchNode.PlayerRgb);
            fresh.Sync(loaded.World, 0.5f, 0f);
            var got = Shown(fresh, c);
            bool same = Same(live, got) && loaded.StateHash() == Sim.StateHash() && loaded.World.Units.LastSwing[c] == U.LastSwing[c]
                && fresh.NoteOf(loaded.World, c) == Units.NoteOf(W, c);
            if (!same && differ++ == 0)
                first = string.Create(CultureInfo.InvariantCulture,
                    $"tick {W.TickNumber} (windup {U.WindupTicks[c]}, cooldown {U.CooldownTicks[c]}, LastSwing {U.LastSwing[c]} / loaded {loaded.World.Units.LastSwing[c]}): live share {live.Share:F3} {live.Deg:F2} deg hidden {live.Hidden}, loaded {got.Share:F3} {got.Deg:F2} deg hidden {got.Hidden}");
            RemoveChild(fresh);
            fresh.Free();
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"({row}) {label}: windup from tick {start}, ended tick {end} as {seen}; {saves} saves loaded into a fresh view, {differ} differ {first}; rule broken on {ruleBad} ticks {firstRule}; stone ever hidden live {hiddenEver}"));
        Check(start >= 0 && end >= 0, $"{label}: no swing (start {start}, end {end})");
        SwingEnd want = ending switch { Ending.Released => SwingEnd.Released, Ending.GivenUp => SwingEnd.GivenUp, _ => SwingEnd.ReleasedNothing };
        Check(seen == want, $"{label}: the sim recorded {seen} (want {want}): the row did not stage its ending");
        Check(differ == 0, $"{label}: {differ} of {saves} loads drawn otherwise than live: {first}");
        Check(ruleBad == 0, $"{label}: the live drawing broke the ending's rule on {ruleBad} ticks: {firstRule}");
        if (type == Swinger && ending == Ending.Released) Check(hiddenEver, $"{label}: the stone was never out after a release");
        Free(c);
        if (U.Alive[d]) Free(d);
    }

    // Player 1's first building type with hit points and no attack, centred on `centre`: its building slot, or -1.
    private int FirstBuilding(int player, NVector2 centre)
    {
        int faction = W.Config.Seats[player].Faction;
        for (int t = 0; t < Data.Buildings.Length; t++)
        {
            BuildingDef def = Data.Buildings[t];
            if (def.Faction != faction || def.Hp <= 0 || def.Attack != null) continue;
            var anchor = centre - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
            var alive = new bool[W.Buildings.Capacity];
            for (int i = 0; i < alive.Length; i++) alive[i] = W.Buildings.Alive[i];
            Sim.Enqueue(Command.SpawnBuilding(player, t, anchor));
            Tick();
            Tick();
            for (int i = 0; i < W.Buildings.Capacity; i++)
                if (W.Buildings.Alive[i] && !alive[i]) return i;
        }
        return -1;
    }

    // (S) a machine freed inside the cooldown of a swing it gave up; a new one takes the slot: no swing, at rest.
    private void ReusedSlotRow()
    {
        AttackDef attack = Data.Units[Swinger].Attack;
        NVector2 spot = FarSpot(60f, 10);
        int c = Spawn(0, Swinger, spot);
        int d = Spawn(1, Still, spot + new NVector2(-12f, 0f));
        Sim.Enqueue(Command.HoldPosition(1, Handle(d)));
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        bool stopped = false;
        for (int t = 0; t < 400; t++)
        {
            Tick();
            Keep(c, d);
            Units.Sync(W, 0.5f, 0f);
            if (!stopped && U.WindupTicks[c] == Math.Max(1, attack.WindupTicks / 2)) { Sim.Enqueue(Command.Stop(0, Handle(c))); stopped = true; }
            else if (stopped && U.WindupTicks[c] == 0 && U.CooldownTicks[c] > 0 && U.LastSwing[c] == SwingEnd.GivenUp) break;
        }
        int oldGen = U.Generation[c];
        bool given = U.LastSwing[c] == SwingEnd.GivenUp && Units.SwingGivenUp(W, c);
        Free(d); // no target in reach, so the new machine stands without a windup of its own
        Free(c); // freed last, so its slot is the next one taken
        int n = Spawn(0, Swinger, spot);
        Units.Sync(W, 0.5f, 0f);
        bool reused = n == c && U.Generation[n] != oldGen;
        GD.Print($"(S) given-up cooldown {given}; freed slot {c} (gen {oldGen}), new machine in slot {n} (gen {(n >= 0 ? U.Generation[n] : -1)}): LastSwing {(n >= 0 ? U.LastSwing[n] : SwingEnd.None)}, note {(n >= 0 ? Units.NoteOf(W, n) : UnitViews.SwingNote.None)}, share {(n >= 0 ? Units.ShownSwing(n) : -1f)}");
        Check(given, "(S) the staged swing was not given up");
        if (Check(reused, $"(S) the new machine did not take the freed slot ({n} vs {c})"))
            Check(U.LastSwing[n] == SwingEnd.None && Units.NoteOf(W, n) == UnitViews.SwingNote.None && Units.ShownSwing(n) == 0f && !Units.ShotHidden(n),
                $"(S) the reused slot reads LastSwing {U.LastSwing[n]}, note {Units.NoteOf(W, n)}, share {Units.ShownSwing(n)}, hidden {Units.ShotHidden(n)}");
        if (n >= 0) Free(n);
    }
}
