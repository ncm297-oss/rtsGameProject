using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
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
/// M8-V1 criteria 8 and 9 on the real Match scene and <see cref="M8TestData.Card"/> (the Heavy Infantry limited to 7; the Cadre
/// Mage's extra ability <see cref="M8TestData.LockedAbility"/> requiring <see cref="M8TestData.LockTech"/>).
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/CardLimitLockTest.tscn</c>; prints "CARD
/// LIMIT LOCK TEST PASS" or FAIL lines. Windowed with <c>-- --shots &lt;dir&gt;</c> it saves the Barracks' card at "5 / 7" and at
/// "7 / 7" (greyed "Limit reached"), and the Mage's card with the locked spell. The test ticks the sim itself and syncs the card
/// after each tick. Rows:
/// <list type="bullet">
/// <item>(C) the count: "0 / 7" with none; "5 / 7" with 3 alive and 2 queued (the 2 through the card's own button); "7 / 7" greyed
/// with "Limit reached"; "6 / 7" the tick a unit dies, and again the tick a queued item is cancelled; a type without a limit shows
/// none; the count's text clear of the hotkey's and the cost's at 1152 x 648.</item>
/// <item>(K) the locked spell: greyed before the research while the ability without a requirement is live; its button press, its
/// hotkey and a Shift press send no command and arm no targeting; lit on the first sync after the tick the research completes, and
/// then arms; with a Mage and another faction's caster selected, nothing breaks.</item>
/// </list>
/// </remarks>
public partial class CardLimitLockTest : Node
{
    private const string Tag = "CARD LIMIT LOCK TEST";
    private readonly List<string> _failures = new();
    private GameData _data = null!;
    private Match _match = null!;
    private Simulation _sim = null!;
    private SelectionController _sel = null!;
    private CommandCard _card = null!;
    private RtsCamera _camera = null!;
    private string? _shots;

    private World W => _sim.World;
    private UnitStore U => _sim.World.Units;
    private BuildingStore B => _sim.World.Buildings;
    private NavGrid G => _sim.World.NavGrid;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at >= 0 && at + 1 < args.Length) _shots = args[at + 1];
        try
        {
            GetTree().Root.Size = new Vector2I(1152, 648); // headless windows are 64 x 64
            await Frame();
            _data = M8TestData.Card();
            _match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
            AddChild(_match);
            _match.Start(_data, LaunchOptions.Parse(new[] { "--seed", "1", "--units", "0", "--mute", "--resources", "high" }));
            var runner = _match.GetNode<SimRunner>("SimRunner");
            runner.ProcessMode = ProcessModeEnum.Disabled; // the test ticks the sim itself
            _sim = runner.Simulation!;
            _sel = _match.GetNode<SelectionController>("SelectionController");
            _card = _match.GetNode<CommandCard>("Hud/CommandCard");
            _camera = _match.GetNode<RtsCamera>("RtsCamera");
            _camera.EdgePanEnabled = false;
            Tick(2);
            await Frame();
            await CountRows();
            await LockRows();
            RemoveChild(_match);
            _match.QueueFree();
            await Frame();
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex}");
        }
        Input.ActionRelease("order_queue");
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    // ---- (C) ----

    private async Task CountRows()
    {
        int heavy = _data.FindUnit(M8TestData.LimitedUnit);
        int barracks = Place(_data.FindBuilding("malazan_barracks"));
        int range = Place(_data.FindBuilding("malazan_crossbow_range"));
        if (!Check(barracks >= 0 && range >= 0, $"(C) barracks {barracks}, range {range}")) return;
        Check(_sel.SelectBuilding(barracks), "(C) the barracks could not be selected");
        _card.Sync();
        int cell = CellOf(CardCommand.Train, heavy);
        if (!Check(cell >= 0, "(C) no Heavy Infantry button on the barracks' card")) return;
        string Text() => _card.LimitAt(cell).Text;
        Check(Text() == "0 / 7" && _card.LimitCountAt(cell) == 0, $"(C) none: '{Text()}'");
        System.Numerics.Vector2 home = SelectionController.SiteCenter(W, barracks) + new System.Numerics.Vector2(0f, 14f);
        var alive = new List<EntityHandle>();
        for (int k = 0; k < 3; k++) alive.Add(SpawnUnit(heavy, home + new System.Numerics.Vector2(k * 2f, 0f)));
        _card.Sync();
        Check(Text() == "3 / 7", $"(C) 3 alive: '{Text()}' the tick they spawned");
        // Two through the card's own button (the player's way).
        int pending = _sim.PendingCommandCount;
        _card.Press(cell);
        _card.Press(cell);
        Check(_sim.PendingCommandCount == pending + 2, $"(C) two presses sent {_sim.PendingCommandCount - pending} Trains");
        Tick(2); // a command enqueued now applies on the tick after next
        _card.Sync();
        Check(Text() == "5 / 7" && QueuedOf(barracks, heavy) == 2, $"(C) 3 alive and {QueuedOf(barracks, heavy)} queued: '{Text()}'");
        GD.Print($"(C) 3 alive and 2 queued: '{Text()}' (reason {(TrainError)_card.ReasonAt(cell)})");
        await Shot("card-count-5");
        for (int k = 0; k < 2; k++) alive.Add(SpawnUnit(heavy, home + new System.Numerics.Vector2(k * 2f, 3f)));
        _card.Sync();
        string greyText = _card.CostAt(cell).Text;
        bool greyed = _card.ButtonAt(cell).Disabled && _card.ReasonAt(cell) == (int)TrainError.LimitReached && greyText == UiText.Shared!.TrainText(TrainError.LimitReached);
        GD.Print($"(C) 5 alive and 2 queued: '{Text()}', greyed {greyed} ('{greyText}')");
        Check(Text() == "7 / 7" && greyed, $"(C) at the limit: '{Text()}', greyed {greyed}, reason {(TrainError)_card.ReasonAt(cell)}, '{greyText}'");
        Overlap(cell);
        await Shot("card-count-7");
        // A press at the limit sends a Train the sim refuses; the card's own Produce asks CanTrain first and sends none.
        pending = _sim.PendingCommandCount;
        _card.Press(cell);
        Check(_sim.PendingCommandCount == pending, $"(C) a greyed press sent {_sim.PendingCommandCount - pending} commands");
        // A death: the count falls the tick it happens.
        U.Free(alive[0]);
        _card.Sync();
        Check(Text() == "6 / 7" && !_card.ButtonAt(cell).Disabled, $"(C) after a death: '{Text()}', disabled {_card.ButtonAt(cell).Disabled}");
        SpawnUnit(heavy, home + new System.Numerics.Vector2(0f, 6f));
        _card.Sync();
        Check(Text() == "7 / 7", $"(C) back at the limit: '{Text()}'");
        // A cancel of the last queued item: the count falls the tick it applies.
        _sim.Enqueue(Command.CancelTrain(0, SelectionController.SiteCenter(W, barracks), 1));
        Tick(1);
        _card.Sync();
        Check(Text() == "7 / 7" && QueuedOf(barracks, heavy) == 2, $"(C) before the cancel applies: '{Text()}', {QueuedOf(barracks, heavy)} queued");
        Tick(1);
        _card.Sync();
        Check(Text() == "6 / 7" && QueuedOf(barracks, heavy) == 1, $"(C) after a cancel: '{Text()}', {QueuedOf(barracks, heavy)} queued");
        GD.Print($"(C) after a death and after a cancel: '{Text()}'");
        // A type without a limit shows none.
        Check(_sel.SelectBuilding(range), "(C) the range could not be selected");
        _card.Sync();
        int shownCounts = 0, trains = 0;
        for (int i = 0; i < CommandCard.Cells; i++)
        {
            if (_card.ActionAt(i) != CardCommand.Train) continue;
            trains++;
            if (_card.LimitAt(i).Text.Length > 0 || _card.LimitCountAt(i) >= 0) shownCounts++;
        }
        Check(trains > 0 && shownCounts == 0, $"(C) the range's {trains} train buttons show {shownCounts} counts");
        _sel.ClearBuilding();
    }

    // The count's text (top right) against the hotkey's (top left) and the cost line's (bottom): the drawn text boxes apart.
    private void Overlap(int cell)
    {
        Rect2 Box(Label l)
        {
            Font font = l.GetThemeFont("font");
            int size = l.GetThemeFontSize("font_size");
            Vector2 s = font.GetStringSize(l.Text, HorizontalAlignment.Left, -1, size);
            float x = l.HorizontalAlignment == HorizontalAlignment.Right ? l.Position.X + l.Size.X - s.X : l.Position.X;
            return new Rect2(new Vector2(x, l.Position.Y), s);
        }
        Rect2 count = Box(_card.LimitAt(cell)), hint = Box(_card.HintAt(cell)), cost = Box(_card.CostAt(cell));
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"(C) at 1152 x 648: count box {count}, hotkey box {hint}, cost box {cost} (button {CommandCard.ButtonWidth} x {CommandCard.ButtonHeight})"));
        Check(!count.Intersects(hint) && !count.Intersects(cost) && count.End.X <= CommandCard.ButtonWidth, $"(C) the count overlaps: count {count}, hotkey {hint}, cost {cost}");
    }

    // ---- (K) ----

    private async Task LockRows()
    {
        int mage = _data.FindUnit("malazan_cadre_mage"), priest = _data.FindUnit("whirlwind_priest");
        int locked = _data.FindAbility(M8TestData.LockedAbility), tech = _data.FindTech(M8TestData.LockTech);
        System.Numerics.Vector2 home = HomeSpot();
        EntityHandle m1 = SpawnUnit(mage, home), m2 = SpawnUnit(mage, home + new System.Numerics.Vector2(2f, 0f));
        EntityHandle p1 = SpawnUnit(priest, home + new System.Numerics.Vector2(0f, 2f));
        _sel.ClearBuilding();
        _sel.Selection.Clear();
        foreach (EntityHandle h in new[] { m1, m2, p1 }) _sel.Selection.Add(h);
        _sel.Subgroups.Update(_sel.Selection.Items, U.TypeId, reset: true);
        _card.Sync();
        int lockedCell = -1, freeCell = -1;
        for (int i = 0; i < CommandCard.Cells; i++)
        {
            if (_card.AbilityAt(i) == locked) lockedCell = i;
            else if (_card.AbilityAt(i) >= 0 && !_data.Abilities[_card.AbilityAt(i)].HasRequirement) freeCell = i;
        }
        if (!Check(lockedCell >= 0 && freeCell >= 0, $"(K) the mage's card: locked cell {lockedCell}, free cell {freeCell} (active type {_sel.Subgroups.ActiveType})")) return;
        bool greyed = _card.AbilitySecondsAt(lockedCell) == CommandCard.LockedAbility && _card.ButtonAt(lockedCell).Disabled && _card.CostAt(lockedCell).Text.Length == 0;
        bool freeLive = _card.AbilitySecondsAt(freeCell) == 0 && !_card.ButtonAt(freeCell).Disabled;
        GD.Print($"(K) before the research: the locked spell greyed {greyed} (shows {_card.AbilitySecondsAt(lockedCell)}), the free one live {freeLive}");
        Check(greyed && freeLive, $"(K) before the research: locked greyed {greyed}, free live {freeLive}");
        // Its tooltip names what it needs as a unit's does (ui.json's "Needs", the tech's displayName: no new text).
        string tip = _card.ButtonAt(lockedCell).TooltipText, needs = $"{UiText.Shared!.Hud(HudText.Needs)} {_data.Techs[tech].DisplayName}";
        Check(tip.EndsWith("\n" + needs, StringComparison.Ordinal) && !_card.ButtonAt(freeCell).TooltipText.Contains(UiText.Shared.Hud(HudText.Needs)),
            $"(K) the locked spell's tooltip '{tip}' does not end with '{needs}' (or the free one names a need)");
        await Shot("card-locked");
        // The press, the hotkey and a Shift press: nothing sent, nothing armed.
        int pending = _sim.PendingCommandCount, casts = _sel.IssuedCount(CommandKind.UseAbility);
        _card.Press(lockedCell);
        bool armedByPress = _sel.Targeting;
        _card.HandleKey(KeyEvent(lockedCell));
        bool armedByKey = _sel.Targeting;
        Input.ActionPress("order_queue");
        _card.Press(lockedCell);
        Input.ActionRelease("order_queue");
        bool directly = _sel.BeginAbility(locked, queued: true);
        Tick(1);
        _card.Sync();
        int sent = _sim.PendingCommandCount - pending + _sel.IssuedCount(CommandKind.UseAbility) - casts;
        GD.Print($"(K) a press, the hotkey and a Shift press on the locked spell: {sent} commands, armed {armedByPress} / {armedByKey} / {_sel.Targeting}, BeginAbility {directly}");
        Check(sent == 0 && !armedByPress && !armedByKey && !_sel.Targeting && !directly, $"(K) the locked spell: {sent} commands, armed {armedByPress} {armedByKey} {_sel.Targeting}, BeginAbility {directly}");
        // The research, then the first sync after the tick it completes.
        int armory = Place(_data.FindBuilding("malazan_armory"));
        if (!Check(armory >= 0, "(K) no armory")) return;
        _sim.Enqueue(Command.Research(0, SelectionController.SiteCenter(W, armory), tech));
        int done = -1, litTick = -1, lockedBefore = 0;
        for (int t = 0; t < 400 && litTick < 0; t++)
        {
            Tick(1);
            _card.Sync();
            bool has = W.HasTech(0, tech);
            if (has && done < 0) done = W.TickNumber;
            if (!has && _card.AbilitySecondsAt(lockedCell) == CommandCard.LockedAbility) lockedBefore++;
            if (_card.AbilitySecondsAt(lockedCell) == 0 && !_card.ButtonAt(lockedCell).Disabled) litTick = W.TickNumber;
        }
        GD.Print($"(K) researched on tick {done}; lit on the sync after tick {litTick}; greyed on {lockedBefore} syncs before");
        Check(done > 0 && litTick == done && lockedBefore > 0, $"(K) researched {done}, lit {litTick}, greyed before {lockedBefore}");
        _card.Press(lockedCell);
        bool armed = _sel.Targeting && _sel.IssuedCount(CommandKind.UseAbility) == casts;
        _sel.CancelTargeting();
        _card.Press(freeCell);
        bool freeArmed = _sel.Targeting;
        _sel.CancelTargeting();
        Check(armed && freeArmed, $"(K) after the research the press arms {armed}; the free spell arms {freeArmed}");
        // The priest's own card (another faction's caster in the selection) still shows its spell, live.
        _sel.Subgroups.Update(_sel.Selection.Items, U.TypeId, reset: true);
        int priestCells = 0;
        for (int tab = 0; tab < 3 && _sel.Subgroups.ActiveType != priest; tab++) _sel.Subgroups.Next();
        _card.Sync();
        for (int i = 0; i < CommandCard.Cells; i++) if (_card.AbilityAt(i) >= 0 && _card.AbilitySecondsAt(i) == 0) priestCells++;
        Check(_sel.Subgroups.ActiveType != priest || priestCells > 0, $"(K) the priest's card: {priestCells} live spells");
        GD.Print($"(K) the other faction's caster: active type {_data.Units[Math.Max(0, _sel.Subgroups.ActiveType)].Key}, {priestCells} live spells");
    }

    private InputEventKey KeyEvent(int cell)
    {
        foreach (InputEvent e in InputMap.ActionGetEvents($"card_{cell}"))
            if (e is InputEventKey k) return new InputEventKey { Keycode = k.Keycode, PhysicalKeycode = k.PhysicalKeycode, Pressed = true };
        throw new InvalidOperationException($"card_{cell} has no key");
    }

    // ---- helpers ----

    private int CellOf(CardCommand kind, int type)
    {
        for (int i = 0; i < CommandCard.Cells; i++) if (_card.ActionAt(i) == kind && _card.TypeAt(i) == type) return i;
        return -1;
    }

    private int QueuedOf(int building, int type)
    {
        int n = 0;
        for (int k = 0; k < B.QueueCount[building]; k++) if (B.QueueTypeAt(building, k) == type && !B.QueueIsTechAt(building, k)) n++;
        return n;
    }

    private System.Numerics.Vector2 HomeSpot()
    {
        for (int k = 0; k < B.Capacity; k++)
            if (B.Alive[k] && B.Owner[k] == 0 && _data.Buildings[B.TypeId[k]].Slot == BuildingSlot.TownHall)
                return SelectionController.SiteCenter(W, k) + new System.Numerics.Vector2(0f, 10f);
        throw new InvalidOperationException("no hall");
    }

    private EntityHandle SpawnUnit(int type, System.Numerics.Vector2 at)
    {
        var before = new bool[U.Capacity];
        for (int i = 0; i < U.Capacity; i++) before[i] = U.Alive[i];
        _sim.Enqueue(Command.SpawnUnit(0, type, at));
        Tick(1);
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !before[i]) return new EntityHandle(i, U.Generation[i]);
        Tick(1);
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i] && !before[i]) return new EntityHandle(i, U.Generation[i]);
        throw new InvalidOperationException($"unit {type} did not spawn");
    }

    // A finished own building of `type` near the hall, through the dev spawn; its slot.
    private int Place(int type)
    {
        System.Numerics.Vector2 near = HomeSpot();
        BuildingDef def = _data.Buildings[type];
        int best = -1;
        float bestD = float.PositiveInfinity;
        for (int cell = 0; cell < G.Width * G.Height; cell++)
        {
            System.Numerics.Vector2 c = StartBase.FootprintCenter(G, def, cell);
            float d = System.Numerics.Vector2.Distance(c, near);
            if (d >= bestD || d < 14f || d > 40f) continue;
            if (!W.CanPlace(0, type, cell, out PlacementError e) && e != PlacementError.CannotAfford && e != PlacementError.Requires) continue;
            bool empty = true;
            for (int i = 0; i < U.Capacity && empty; i++)
                if (U.Alive[i] && MathF.Abs(U.Position[i].X - c.X) < def.FootprintWidth + 3f && MathF.Abs(U.Position[i].Y - c.Y) < def.FootprintHeight + 3f) empty = false;
            if (empty) (best, bestD) = (cell, d);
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

    private SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Shot(string name)
    {
        if (_shots == null || DisplayServer.GetName() == "headless") return;
        await Frame();
        await Frame();
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = $"{_shots}/{name}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"screenshot {path}");
    }

    private bool Check(bool ok, string message)
    {
        if (!ok) _failures.Add(message);
        return ok;
    }
}
