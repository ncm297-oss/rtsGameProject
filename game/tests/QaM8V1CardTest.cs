using System;
using System.Collections.Generic;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;

namespace Rts.Game.Tests;

/// <summary>
/// QA for M8-V1 (session 2026-11-30-0427): the limit count on edges the developer's CardLimitLockTest leaves, on
/// <see cref="M8TestData.Card"/> (the Heavy Infantry limited to 7).
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM8V1CardTest.tscn</c>; prints
/// "QA M8V1 CARD TEST PASS" or FAIL lines. Rows: (2) two Barracks: each one's card shows the player's one count (alive plus
/// every queue), and a Train queued at one moves the other's count the tick it applies; (P) past the limit (units made
/// outside the queue rule, as a summon or the dev spawn does): "9 / 7", greyed "Limit reached", and back under it the tick
/// enough die; (H) a held hotkey (echo events) on a locked spell sends nothing.
/// </remarks>
public partial class QaM8V1CardTest : Node
{
    private const string Tag = "QA M8V1 CARD TEST";
    private readonly List<string> _failures = new();
    private GameData _data = null!;
    private Match _match = null!;
    private Simulation _sim = null!;
    private SelectionController _sel = null!;
    private CommandCard _card = null!;

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;
    private BuildingStore B => _sim.World.Buildings;
    private NavGrid G => _sim.World.NavGrid;

    public override async void _Ready()
    {
        try
        {
            GetTree().Root.Size = new Vector2I(1152, 648);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            _data = M8TestData.Card();
            _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
            AddChild(_match);
            _match.Start(_data, LaunchOptions.Parse(new[] { "--seed", "1", "--units", "0", "--mute", "--resources", "high" }));
            var runner = _match.GetNode<SimRunner>("SimRunner");
            runner.ProcessMode = ProcessModeEnum.Disabled;
            _sim = runner.Simulation!;
            _sel = _match.GetNode<SelectionController>("SelectionController");
            _card = _match.GetNode<CommandCard>("Hud/CommandCard");
            _match.GetNode<RtsCamera>("RtsCamera").EdgePanEnabled = false;
            Tick(2);
            Rows();
            RemoveChild(_match);
            _match.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    private void Rows()
    {
        int heavy = _data.FindUnit(M8TestData.LimitedUnit), barracksType = _data.FindBuilding("malazan_barracks");
        int b1 = Place(barracksType, new List<int>()), b2 = Place(barracksType, new List<int> { b1 });
        if (!Check(b1 >= 0 && b2 >= 0, $"(2) barracks {b1} {b2}")) return;
        int cell = Show(b1, heavy);
        if (!Check(cell >= 0, "(2) no Heavy button")) return;
        // (2) one queued at each.
        _sim.Enqueue(Command.Train(0, SelectionController.SiteCenter(W, b1), heavy));
        _sim.Enqueue(Command.Train(0, SelectionController.SiteCenter(W, b2), heavy));
        Tick(2);
        string t1 = Text(b1, heavy), t2 = Text(b2, heavy);
        GD.Print($"(2) one Heavy queued at each Barracks: the first's card '{t1}', the second's '{t2}'");
        Check(t1 == "2 / 7" && t2 == "2 / 7", $"(2) '{t1}' / '{t2}'");
        // (P) past the limit by the dev spawn (outside the queue rule).
        var home = SelectionController.SiteCenter(W, b1) + new System.Numerics.Vector2(0f, 14f);
        var made = new List<EntityHandle>();
        for (int k = 0; k < 7; k++) made.Add(Spawn(heavy, home + new System.Numerics.Vector2(k * 1.8f, 0f)));
        string past = Text(b1, heavy);
        bool greyed = _card.ButtonAt(cell).Disabled && _card.ReasonAt(cell) == (int)TrainError.LimitReached;
        W.UnitLimit(0, heavy, out int count, out int limit);
        GD.Print($"(P) {count} counted against {limit}: the card '{past}', greyed {greyed}");
        Check(past == $"{count} / {limit}" && count > limit && greyed, $"(P) '{past}' for {count} / {limit}, greyed {greyed}");
        // Back under: free enough the same tick, the card follows on the next sync.
        int drop = count - limit + 1;
        for (int k = 0; k < drop; k++) U.Free(made[k]);
        string under = Text(b1, heavy);
        W.UnitLimit(0, heavy, out count, out _);
        bool lit = !_card.ButtonAt(cell).Disabled;
        GD.Print($"(P) after {drop} deaths: '{under}', button lit {lit}");
        Check(under == $"{count} / {limit}" && count == limit - 1 && lit, $"(P) after deaths: '{under}' ({count}), lit {lit}");
        // (C) session 2026-11-30-2120: the population cap full as well. A queued Heavy that cannot spawn (no room) still counts
        // against the limit (the rule counts queued items): the card shows the full count, greyed "Limit reached".
        int laborer = _data.FindUnit("malazan_laborer");
        var fillers = new List<EntityHandle>();
        for (int k = 0; k < 200 && W.HalfPop[0] < W.HalfPopCap[0]; k++)
            fillers.Add(Spawn(laborer, home + new System.Numerics.Vector2(-20f + (k % 12) * 1.6f, 6f + (k / 12) * 1.6f)));
        bool capped = W.HalfPop[0] >= W.HalfPopCap[0];
        _sim.Enqueue(Command.Train(0, SelectionController.SiteCenter(W, b1), heavy));
        Tick(40);
        W.UnitLimit(0, heavy, out count, out limit);
        string full = Text(b1, heavy);
        bool fullGrey = _card.ButtonAt(cell).Disabled && _card.ReasonAt(cell) == (int)TrainError.LimitReached;
        GD.Print($"(C) population {W.HalfPop[0]} / {W.HalfPopCap[0]} (half-pop, capped {capped}), a Heavy queued 40 ticks: {count} counted against {limit}: the card '{full}', greyed {fullGrey}");
        Check(capped && count == limit && full == $"{count} / {limit}" && fullGrey, $"(C) capped {capped}: '{full}' for {count} / {limit}, greyed {fullGrey}");
        foreach (EntityHandle f in fillers) if (U.IsAlive(f)) U.Free(f);
        // (H) a locked spell's hotkey held (echo events) after a plain press: nothing sent, nothing armed.
        int mage = _data.FindUnit("malazan_cadre_mage"), locked = _data.FindAbility(M8TestData.LockedAbility);
        EntityHandle m = Spawn(mage, home + new System.Numerics.Vector2(0f, 4f));
        _sel.ClearBuilding();
        _sel.Selection.Clear();
        _sel.Selection.Add(m);
        _sel.Subgroups.Update(_sel.Selection.Items, U.TypeId, reset: true);
        _card.Sync();
        int lockedCell = -1;
        for (int i = 0; i < CommandCard.Cells; i++) if (_card.AbilityAt(i) == locked) lockedCell = i;
        if (!Check(lockedCell >= 0, "(H) no locked cell")) return;
        InputEventKey key = KeyOf(lockedCell);
        int pending = _sim.PendingCommandCount;
        bool any = false;
        for (int k = 0; k < 20; k++)
        {
            var e = (InputEventKey)key.Duplicate();
            e.Pressed = true;
            e.Echo = k > 0;
            any |= _card.HandleKey(e) && _sel.Targeting;
            _sel.BeginAbility(locked, queued: false);
            any |= _sel.Targeting;
        }
        Tick(1);
        GD.Print($"(H) a held key on the locked spell: {_sim.PendingCommandCount - pending} commands, armed {any}");
        Check(_sim.PendingCommandCount == pending && !any, $"(H) held key: {_sim.PendingCommandCount - pending} commands, armed {any}");
    }

    private string Text(int building, int type)
    {
        int cell = Show(building, type);
        return cell < 0 ? "<none>" : _card.LimitAt(cell).Text;
    }

    private int Show(int building, int type)
    {
        _sel.Selection.Clear();
        if (!_sel.SelectBuilding(building)) return -1;
        _card.Sync();
        for (int i = 0; i < CommandCard.Cells; i++) if (_card.ActionAt(i) == CardCommand.Train && _card.TypeAt(i) == type) return i;
        return -1;
    }

    private InputEventKey KeyOf(int cell)
    {
        foreach (InputEvent e in InputMap.ActionGetEvents($"card_{cell}"))
            if (e is InputEventKey k) return new InputEventKey { Keycode = k.Keycode, PhysicalKeycode = k.PhysicalKeycode };
        throw new InvalidOperationException($"card_{cell} has no key");
    }

    private EntityHandle Spawn(int type, System.Numerics.Vector2 at)
    {
        var before = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) before[i] = U.Alive[i];
        _sim.Enqueue(Command.SpawnUnit(0, type, at));
        for (int t = 0; t < 2; t++)
        {
            Tick(1);
            for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !before[i]) return new EntityHandle(i, U.Generation[i]);
        }
        throw new InvalidOperationException($"unit {type} did not spawn");
    }

    private int Place(int type, List<int> taken)
    {
        System.Numerics.Vector2 near = default;
        for (int k = 0; k < B.Capacity; k++)
            if (B.Alive[k] && B.Owner[k] == 0 && _data.Buildings[B.TypeId[k]].Slot == BuildingSlot.TownHall) near = SelectionController.SiteCenter(W, k);
        BuildingDef def = _data.Buildings[type];
        int best = -1;
        float bestD = float.PositiveInfinity;
        for (int cell = 0; cell < G.Width * G.Height; cell++)
        {
            System.Numerics.Vector2 c = StartBase.FootprintCenter(G, def, cell);
            float d = System.Numerics.Vector2.Distance(c, near);
            if (d >= bestD || d < 14f || d > 45f) continue;
            if (!W.CanPlace(0, type, cell, out PlacementError e) && e != PlacementError.CannotAfford && e != PlacementError.Requires) continue;
            bool clear = true;
            foreach (int t in taken)
                if (System.Numerics.Vector2.Distance(SelectionController.SiteCenter(W, t), c) < def.FootprintWidth + 6f) clear = false;
            if (clear) (best, bestD) = (cell, d);
        }
        if (best < 0) return -1;
        var before = new bool[B.Capacity];
        for (int i = 0; i < B.Capacity; i++) before[i] = B.Alive[i];
        _sim.Enqueue(Command.SpawnBuilding(0, type, PlacementGhost.AnchorPoint(G, best)));
        Tick(2);
        for (int i = 0; i < B.Capacity; i++) if (B.Alive[i] && !before[i]) return i;
        return -1;
    }

    private void Tick(int n)
    {
        for (int i = 0; i < n; i++) _sim.Tick();
    }

    private bool Check(bool ok, string message)
    {
        if (!ok) _failures.Add(message);
        return ok;
    }
}
