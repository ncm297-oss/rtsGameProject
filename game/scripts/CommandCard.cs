using System;
using System.Globalization;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;

namespace Rts.Game;

/// <summary>The HUD's command card, bottom right (docs/02 "HUD layout"; M3-V2): a 5 x 3 grid of buttons keyed <c>Q W E R T / A S D F G / Z X C V B</c>, the worker build menus and the placement ghost's lifecycle.</summary>
/// <remarks>
/// Contents follow the selection: units show Attack (A), Stop (S), Hold (H) and Move (M) on the middle row; when the
/// active Tab subgroup is a <c>worker</c> type also Build advanced (V) and Build basic (B) on the V and B cells; B / V
/// open a build menu, whose entries (<c>ui.json</c> <c>buildMenus</c>, the faction's building of each slot) take the grid
/// cells in order with their grid keys (docs/02 "Grid hotkeys": a menu owns the whole grid, so A picks its sixth entry,
/// not attack-move); picking one raises the <see cref="BuildGhost"/>. A selected own site shows Cancel on the B cell. A
/// selected own finished building shows its production card (M3-V3, <see cref="ProductionMenu"/>): the units it trains,
/// then the techs it researches, on cells 0, 1, 2 ... with their grid keys; each frame a button is greyed when
/// <c>World.CanTrain</c> / <c>CanResearch</c> refuses, its cost line replaced by the reason (<c>ui.json</c> <c>train</c> /
/// <c>research</c>), and only a change of reason rewrites it; a researched or queued tech reads so even when the sim's first
/// reason is its unmet <c>requires</c> (M3-V4, BUG-0126). A build-menu entry whose <c>requires</c> is unmet is greyed
/// "Locked" (<c>placement.requires</c>) but stays pressable: its ghost is red with the same reason. Esc or a right click closes a menu and its ghost. A button
/// press does exactly what its key does (the same <see cref="SelectionController"/> call). Labels come from
/// <see cref="UiText"/> or the building's, unit's or tech's <c>displayName</c>, the tooltip from its <c>description</c>,
/// cost (faction resource names) and <c>requires</c> ("Needs ..." with display names), all built in <see cref="Init"/>;
/// a button's text is written only when the card's contents change (<see cref="Layouts"/>), so a steady frame allocates
/// nothing. Since M4-V6a a unit card also shows the abilities of the active Tab subgroup's type on the top row (Q W E R,
/// docs/03 "Implementation (M4-V6a)"): the ability's <c>displayName</c>, its grid key, a tooltip of its <c>description</c>
/// and range / radius / cooldown (<c>ui.json</c> <c>hud</c> labels); dimmed with the seconds left while no selected unit
/// that has it is off cooldown (<see cref="AbilityCaster.SoonestReady"/>); a press or its key arms ability targeting
/// (<see cref="SelectionController.BeginAbility"/>); M4-V6d: a no-target (selfAura) ability's press casts at once instead
/// (Shift queues it) and its tooltip has no range. Holds view state only (which menu is open).
/// M8-V1: a train button of a unit type with a limit (<c>maxAlive</c>) shows "count / limit" at its top right
/// (<c>World.UnitLimit</c>: alive plus queued), greyed or not, rewritten the frame the count changes; an ability whose
/// <c>requires</c> the local player has not met (<c>World.IsAbilityUnlocked</c>) is greyed with no line, and its press or key
/// arms and sends nothing (<see cref="SelectionController.BeginAbility"/> asks too).
/// </remarks>
public partial class CommandCard : Control
{
    // Cached so per-frame and per-click lookups do not allocate a StringName from a string (BUG-0341).
    private static readonly StringName OrderQueue = "order_queue";

    /// <summary>Grid columns and rows (docs/02: 5 x 3).</summary>
    public const int Columns = 5, Rows = 3, Cells = Columns * Rows;

    /// <summary>Button size and gap in pixels.</summary>
    public const float ButtonWidth = 92f, ButtonHeight = 60f, Gap = 4f;

    // The grid cells of the unit commands: the middle row from A, then V and B on the bottom row.
    private const int AttackCell = 5, StopCell = 6, HoldCell = 7, MoveCell = 8, AdvancedCell = 13, BasicCell = 14, CancelCell = 14;

    private enum Mode { None = -1, Empty, Units, Workers, BasicMenu, AdvancedMenu, Site, Production }

    private static readonly StringName FontColor = "font_color";
    private static readonly Color CostColor = new(0.85f, 0.85f, 0.85f);
    private static readonly Color ReasonColor = new(1f, 0.45f, 0.4f);
    private static readonly Color LimitColor = new(0.8f, 0.9f, 1f);

    /// <summary>A greyed production button's name and hotkey labels are drawn at this alpha (BUG-0123: Godot's disabled style doesn't reach child labels); the reason line stays full strength.</summary>
    public const float DimAlpha = 0.5f;

    private static readonly Color Dimmed = new(1f, 1f, 1f, DimAlpha);

    private SimRunner? _runner;
    private SelectionController _sel = null!;
    private BuildGhost _ghost = null!;
    private UiText _ui = null!;
    private GameData _data = null!;

    private readonly Button[] _buttons = new Button[Cells];
    private readonly Label[] _names = new Label[Cells];
    private readonly Label[] _hints = new Label[Cells];
    private readonly Label[] _costs = new Label[Cells];
    // M8-V1: a limited unit's "count / limit" (top right), the count on show per cell (-1: none), and per unit type the
    // texts made so far, index count (a limited type's 0 to its limit made in Init; a count past it is made when it shows).
    private readonly Label[] _limits = new Label[Cells];
    private readonly int[] _shownCount = new int[Cells];
    private string[][] _limitText = Array.Empty<string[]>();
    private readonly StringName[] _cardActions = new StringName[Cells];
    private readonly string[] _gridKeys = new string[Cells];
    // M6-V8: the KeyMap.Version the key names were read at; a rebind re-reads them and lays the card out again.
    private int _keysVersion = -1;
    // The input action whose key a command button's hint shows (index = CardCommand; null for none).
    private static readonly string?[] CommandActions = BuildCommandActions();
    private readonly CardCommand[] _actions = new CardCommand[Cells];
    private readonly int[] _types = new int[Cells];
    private readonly int[] _basic = new int[UiText.MaxMenuEntries], _advanced = new int[UiText.MaxMenuEntries];
    private int _basicCount, _advancedCount;
    private string[] _costText = Array.Empty<string>(), _tooltip = Array.Empty<string>();
    private string[] _unitCost = Array.Empty<string>(), _unitTip = Array.Empty<string>();
    private string[] _techCost = Array.Empty<string>(), _techTip = Array.Empty<string>();
    private readonly ProductionEntry[] _entries = new ProductionEntry[Cells];
    // Per cell of a production card: the reason on show (TrainError or ResearchError as int; -1 not set since the layout).
    private readonly int[] _shownReason = new int[Cells];
    private int _shownBuilding = -1, _shownBuildingGen;

    private Mode _menu = Mode.None;
    private Mode _shown = Mode.None;
    private int _placed;
    // The anchor this ghost last placed at (-1 none): a Shift-click on it again would only queue a copy (BUG-0122).
    private int _lastPlaced = -1;
    // Per cell: the name's font size on show; per building / unit / tech id: the size its displayName fits at (BUG-0122).
    private readonly int[] _nameSizeShown = new int[Cells];
    private int[] _placeNameSize = Array.Empty<int>(), _unitNameSize = Array.Empty<int>(), _techNameSize = Array.Empty<int>();
    // M4-V6a: per ability id its tooltip and name size; per whole second of cooldown its "12 s" text; the type whose abilities are on show.
    private string[] _abilityTip = Array.Empty<string>(), _secondsText = Array.Empty<string>();
    private int[] _abilityNameSize = Array.Empty<int>();
    private int _abilityType = -1;

    /// <summary>The name label's font size, and the smallest it shrinks to so a long word ("Quartermaster's") never breaks mid-word.</summary>
    public const int NameFontSize = 12, NameMinFontSize = 9;

    /// <summary>
    /// True in replay playback (M6-V9): the card still follows the selection but every button is greyed and dimmed, a press or a
    /// grid key does nothing, and no build menu opens. Set before the first <see cref="Sync"/> of the match.
    /// </summary>
    public bool ReadOnly { get; set; }

    // The layout (Layouts) the read-only greying was last applied to.
    private int _greyedLayout = -1;

    /// <summary>Times the card's contents were rewritten (only when what it shows changes).</summary>
    public int Layouts { get; private set; }

    /// <summary>True while a build menu (and maybe its ghost) is open.</summary>
    public bool MenuOpen => _menu != Mode.None;

    /// <summary>True for the advanced (Age II) menu, false for the basic one (meaningful while <see cref="MenuOpen"/>).</summary>
    public bool AdvancedMenuOpen => _menu == Mode.AdvancedMenu;

    /// <summary>True while the placement ghost is up.</summary>
    public bool GhostActive => _ghost != null && _ghost.Active;

    /// <summary>The ghost this card raises.</summary>
    public BuildGhost Ghost => _ghost;

    /// <summary>What grid cell <paramref name="i"/> (0 = Q ... 14 = B) does now.</summary>
    public CardCommand ActionAt(int i) => (uint)i < Cells ? _actions[i] : CardCommand.None;

    /// <summary>The building type of a <see cref="CardCommand.Place"/> cell, the unit type of a <see cref="CardCommand.Train"/> cell or the tech of a <see cref="CardCommand.Research"/> cell, else -1.</summary>
    public int TypeAt(int i) => (uint)i < Cells && _actions[i] is CardCommand.Place or CardCommand.Train or CardCommand.Research ? _types[i] : -1;

    /// <summary>The refusal a production or build-menu cell shows now (<see cref="TrainError"/> for a Train cell, <see cref="ResearchError"/> for a Research cell, <see cref="PlacementError"/> for a Place cell, as int; 0 = live), or -1 for any other cell.</summary>
    public int ReasonAt(int i) => (uint)i < Cells && _actions[i] is CardCommand.Train or CardCommand.Research or CardCommand.Place ? _shownReason[i] : -1;

    /// <summary>The ability id of an <see cref="CardCommand.Ability"/> cell, else -1 (M4-V6a).</summary>
    public int AbilityAt(int i) => (uint)i < Cells && _actions[i] == CardCommand.Ability ? _types[i] : -1;

    /// <summary>The whole seconds of cooldown an <see cref="CardCommand.Ability"/> cell shows (0 = live; -1 not set yet or not an ability cell; M4-V6a; M8-V1: <see cref="LockedAbility"/> while its <c>requires</c> is unmet).</summary>
    public int AbilitySecondsAt(int i) => (uint)i < Cells && _actions[i] == CardCommand.Ability ? _shownReason[i] : -1;

    /// <summary>The ability id of the visible <see cref="CardCommand.Ability"/> button under the cursor, else -1 (M4-V6d: <see cref="AbilityViews"/> draws a no-target ability's radius round its caster while it is hovered). Allocation-free.</summary>
    public int HoveredAbility
    {
        get
        {
            for (int i = 0; i < Cells; i++)
                if (_actions[i] == CardCommand.Ability && _buttons[i].Visible && _buttons[i].IsHovered()) return _types[i];
            return -1;
        }
    }

    /// <summary>The button of grid cell <paramref name="i"/>.</summary>
    public Button ButtonAt(int i) => _buttons[i];

    /// <summary>The name label of grid cell <paramref name="i"/>: the command's or building's display name.</summary>
    public Label NameAt(int i) => _names[i];

    /// <summary>The hotkey hint label of grid cell <paramref name="i"/>.</summary>
    public Label HintAt(int i) => _hints[i];

    /// <summary>The cost label of grid cell <paramref name="i"/> (build menu entries).</summary>
    public Label CostAt(int i) => _costs[i];

    /// <summary>The limit label of grid cell <paramref name="i"/> (M8-V1: "count / limit" on a limited unit's train button, else empty).</summary>
    public Label LimitAt(int i) => _limits[i];

    /// <summary>The count a train cell's limit label shows (M8-V1, <c>World.UnitLimit</c>: alive plus queued), or -1 when it shows none.</summary>
    public int LimitCountAt(int i) => (uint)i < Cells ? _shownCount[i] : -1;

    /// <summary>What an ability cell shows for an ability whose <c>requires</c> the local player has not met (M8-V1): <see cref="AbilitySecondsAt"/>'s value then.</summary>
    public const int LockedAbility = -2;

    /// <summary>The text a limited unit's button shows (M8-V1): digits and a slash, no word, so no player-facing text in C#.</summary>
    public static string LimitText(int count, int limit) => string.Create(CultureInfo.InvariantCulture, $"{count} / {limit}");

    /// <summary>The grid key name of cell <paramref name="i"/> from the input map (<c>card_&lt;i&gt;</c>).</summary>
    public string GridKey(int i) => _gridKeys[i];

    public override void _Ready()
    {
        // Only the visible buttons take clicks; the empty cells and gaps let them through to the map.
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(Columns * ButtonWidth + (Columns - 1) * Gap, Rows * ButtonHeight + (Rows - 1) * Gap);
        for (int i = 0; i < Cells; i++)
        {
            int index = i;
            var b = new Button
            {
                Name = $"Cell{i}",
                Position = new Vector2(i % Columns * (ButtonWidth + Gap), i / Columns * (ButtonHeight + Gap)),
                Size = new Vector2(ButtonWidth, ButtonHeight),
                FocusMode = FocusModeEnum.None,
                Visible = false,
            };
            // The name sits between the hint (top left) and the cost (bottom right), wrapping onto two lines.
            var name = new Label
            {
                Name = "Name", Position = new Vector2(2f, 13f), Size = new Vector2(ButtonWidth - 4f, 32f), MouseFilter = MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, ClipText = true,
            };
            name.AddThemeFontSizeOverride("font_size", NameFontSize);
            name.AddThemeConstantOverride("line_spacing", -2);
            var hint = new Label { Name = "Hint", Position = new Vector2(4f, 1f), MouseFilter = MouseFilterEnum.Ignore };
            hint.AddThemeFontSizeOverride("font_size", 11);
            hint.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.35f));
            var cost = new Label
            {
                Name = "Cost", Position = new Vector2(0f, ButtonHeight - 17f), Size = new Vector2(ButtonWidth - 4f, 16f),
                HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = MouseFilterEnum.Ignore,
            };
            cost.AddThemeFontSizeOverride("font_size", 10);
            cost.AddThemeColorOverride("font_color", new Color(0.85f, 0.85f, 0.85f));
            // M8-V1: a limited unit's count, top right, across from the hotkey (which is one or two letters, top left).
            var limit = new Label
            {
                Name = "Limit", Position = new Vector2(ButtonWidth / 2f, 1f), Size = new Vector2(ButtonWidth / 2f - 4f, 14f),
                HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = MouseFilterEnum.Ignore,
            };
            limit.AddThemeFontSizeOverride("font_size", 10);
            limit.AddThemeColorOverride("font_color", LimitColor);
            b.AddChild(name);
            b.AddChild(hint);
            b.AddChild(cost);
            b.AddChild(limit);
            _limits[i] = limit;
            b.Pressed += () => Press(index);
            AddChild(b);
            _buttons[i] = b;
            _names[i] = name;
            _nameSizeShown[i] = NameFontSize;
            _hints[i] = hint;
            _costs[i] = cost;
            _cardActions[i] = new StringName($"card_{i}");
        }
        ReadKeyNames();
    }

    // The grid keys' names and the order keys' names from the input map (M6-V8: after a rebind too).
    private void ReadKeyNames()
    {
        _keysVersion = KeyMap.Version;
        for (int i = 0; i < Cells; i++) _gridKeys[i] = KeyName(_cardActions[i]);
    }

    private static string?[] BuildCommandActions()
    {
        var a = new string?[UiText.CommandIds.Length];
        a[(int)CardCommand.Move] = "order_move";
        a[(int)CardCommand.AttackMove] = "order_attack_move";
        a[(int)CardCommand.Stop] = "order_stop";
        a[(int)CardCommand.Hold] = "order_hold";
        a[(int)CardCommand.BuildBasic] = "build_basic";
        a[(int)CardCommand.BuildAdvanced] = "build_advanced";
        a[(int)CardCommand.Cancel] = $"card_{CancelCell}";
        return a;
    }

    // A command button's hint: its action's key as bound now (M6-V8), else the ui.json hint.
    private string CommandHintText(CardCommand c)
    {
        string? action = (uint)c < (uint)CommandActions.Length ? CommandActions[(int)c] : null;
        string key = action != null ? KeyName(action) : "";
        return key.Length > 0 ? key : _ui.CommandHint(c);
    }

    /// <summary>Connects the card to the match; call once after the sim exists. <paramref name="ui"/> is the loaded <c>ui.json</c>.</summary>
    public void Init(SimRunner runner, SelectionController selection, BuildGhost ghost, UiText ui)
    {
        _runner = runner;
        _sel = selection;
        _ghost = ghost;
        _ui = ui;
        World world = runner.Simulation!.World;
        _data = world.Data;
        int faction = world.FactionOf(SelectionController.LocalPlayer);
        _basicCount = BuildMenu.Entries(_data.Buildings, faction, ui.BasicMenu, _basic);
        _advancedCount = BuildMenu.Entries(_data.Buildings, faction, ui.AdvancedMenu, _advanced);
        // Every string a button can show is made here, once.
        FactionDef f = _data.Factions[Math.Max(faction, 0)];
        _costText = new string[_data.Buildings.Length];
        _tooltip = new string[_data.Buildings.Length];
        for (int t = 0; t < _data.Buildings.Length; t++)
        {
            BuildingDef def = _data.Buildings[t];
            _costText[t] = string.Create(CultureInfo.InvariantCulture, $"{def.CostGold} / {def.CostWood}");
            _tooltip[t] = string.Create(CultureInfo.InvariantCulture, $"{TooltipWrap.Wrap(def.Description)}\n{f.GoldName} {def.CostGold}  {f.WoodName} {def.CostWood}");
        }
        _unitCost = new string[_data.Units.Length];
        _unitTip = new string[_data.Units.Length];
        _limitText = new string[_data.Units.Length][];
        for (int t = 0; t < _data.Units.Length; t++)
        {
            UnitDef def = _data.Units[t];
            _unitCost[t] = string.Create(CultureInfo.InvariantCulture, $"{def.CostGold} / {def.CostWood}");
            _unitTip[t] = Tooltip(def.Description, f, def.CostGold, def.CostWood, def.Requires, ui);
            // M8-V1: every count a limited type shows in play (0 to its limit), made once.
            _limitText[t] = new string[def.MaxAlive > 0 ? def.MaxAlive + 1 : 0];
            for (int c = 0; c < _limitText[t].Length; c++) _limitText[t][c] = LimitText(c, def.MaxAlive);
        }
        _techCost = new string[_data.Techs.Length];
        _techTip = new string[_data.Techs.Length];
        for (int t = 0; t < _data.Techs.Length; t++)
        {
            TechDef def = _data.Techs[t];
            _techCost[t] = string.Create(CultureInfo.InvariantCulture, $"{def.CostGold} / {def.CostWood}");
            _techTip[t] = Tooltip(def.Description, f, def.CostGold, def.CostWood, def.Requires, ui);
        }
        _placeNameSize = new int[_data.Buildings.Length];
        for (int t = 0; t < _data.Buildings.Length; t++) _placeNameSize[t] = FitNameSize(_data.Buildings[t].DisplayName);
        _unitNameSize = new int[_data.Units.Length];
        for (int t = 0; t < _data.Units.Length; t++) _unitNameSize[t] = FitNameSize(_data.Units[t].DisplayName);
        _techNameSize = new int[_data.Techs.Length];
        for (int t = 0; t < _data.Techs.Length; t++) _techNameSize[t] = FitNameSize(_data.Techs[t].DisplayName);
        _abilityTip = new string[_data.Abilities.Length];
        _abilityNameSize = new int[_data.Abilities.Length];
        int maxSeconds = 0;
        for (int a = 0; a < _data.Abilities.Length; a++)
        {
            AbilityDef def = _data.Abilities[a];
            _abilityTip[a] = AbilityTooltip(def, ui);
            // M8-V1: an ability with requires names them as a unit's or tech's tooltip does (ui.json's "Needs", the data's names).
            if (!def.Requires.IsDefaultOrEmpty) _abilityTip[a] = $"{_abilityTip[a]}\n{ui.Hud(HudText.Needs)} {RequirementNames(def.Requires)}";
            _abilityNameSize[a] = FitNameSize(def.DisplayName);
            maxSeconds = Math.Max(maxSeconds, CeilSeconds(def.CooldownTicks));
        }
        _secondsText = new string[maxSeconds + 1];
        for (int sec = 0; sec <= maxSeconds; sec++)
            _secondsText[sec] = string.Create(CultureInfo.InvariantCulture, $"{sec} {ui.Hud(HudText.Seconds)}");
        selection.Card = this;
        _shown = Mode.None;
        Sync();
    }

    public override void _Process(double delta) => Sync();

    /// <summary>Brings the card in line with the selection: closes a menu the selection no longer allows and rewrites the buttons when what they should show changed. Allocation-free when nothing changed.</summary>
    public void Sync()
    {
        if (_runner?.Simulation is not Simulation sim) return;
        if (_keysVersion != KeyMap.Version)
        {
            ReadKeyNames();
            _shown = Mode.None; // the hints change: lay the buttons out again
        }
        Mode want;
        int building = _sel.SelectedBuilding;
        if (building >= 0)
        {
            if (MenuOpen) CloseMenu();
            BuildingStore b = sim.World.Buildings;
            want = b.UnderConstruction[building] ? Mode.Site : b.Owner[building] == SelectionController.LocalPlayer ? Mode.Production : Mode.Empty;
            // Another building of a different type needs its own buttons.
            if (want == Mode.Production && _shown == Mode.Production && (building != _shownBuilding || b.Generation[building] != _shownBuildingGen))
                _shown = Mode.None;
        }
        else if (_sel.Selection.Count == 0)
        {
            if (MenuOpen) CloseMenu();
            want = Mode.Empty;
        }
        else if (!_sel.ActiveSubgroupIsWorker || _sel.LiveWorkerCount() == 0)
        {
            if (MenuOpen) CloseMenu();
            want = _sel.Selection.Count > 0 ? Mode.Units : Mode.Empty;
        }
        else want = MenuOpen ? _menu : Mode.Workers;
        // A unit card's ability row follows the active Tab subgroup's type (M4-V6a).
        if (want is Mode.Units or Mode.Workers && _shown == want && _sel.Subgroups.ActiveType != _abilityType) _shown = Mode.None;
        if (want != _shown) Layout(want, building);
        if (ReadOnly)
        {
            GreyAll();
            // M8-V1: a limited unit's count reads the same in playback.
            if (_shown == Mode.Production)
                for (int i = 0; i < Cells; i++) if (_actions[i] == CardCommand.Train) ShowLimit(sim.World, i);
            return;
        }
        if (_shown == Mode.Production) Grey(sim.World, building);
        else if (_shown is Mode.BasicMenu or Mode.AdvancedMenu) GreyPlaces(sim.World);
        else if (_shown is Mode.Units or Mode.Workers) GreyAbilities(sim.World);
    }

    // Dims each ability button while no selected unit that has it is off cooldown, with the whole seconds left (rounded
    // up) as its bottom line; touches a button only when that number changed. M8-V1: an ability whose requires the local
    // player has not met (World.IsAbilityUnlocked) is greyed with no line (no new text), and lit the first frame it is met.
    private void GreyAbilities(World world)
    {
        for (int i = 0; i < Cells; i++)
        {
            if (_actions[i] != CardCommand.Ability) continue;
            int shown;
            if (!world.IsAbilityUnlocked(SelectionController.LocalPlayer, _types[i])) shown = LockedAbility;
            else
            {
                int left = _sel.SoonestReady(_types[i]);
                shown = Math.Min(left <= 0 ? 0 : CeilSeconds(left), _secondsText.Length - 1);
            }
            if (shown == _shownReason[i]) continue;
            _shownReason[i] = shown;
            bool ok = shown == 0;
            _buttons[i].Disabled = !ok;
            _costs[i].Text = shown > 0 ? _secondsText[shown] : "";
            _costs[i].AddThemeColorOverride(FontColor, CostColor);
            _names[i].Modulate = _hints[i].Modulate = ok ? Colors.White : Dimmed;
        }
    }

    // M6-V9: playback greys every shown button and dims its labels, once per layout.
    private void GreyAll()
    {
        if (_greyedLayout == Layouts) return;
        _greyedLayout = Layouts;
        for (int i = 0; i < Cells; i++)
        {
            if (_actions[i] == CardCommand.None) continue;
            _buttons[i].Disabled = true;
            _names[i].Modulate = _hints[i].Modulate = Dimmed;
        }
    }

    private static int CeilSeconds(int ticks) => (ticks + SimConstants.TicksPerSecond - 1) / SimConstants.TicksPerSecond;

    // "<description>\nRange 16 m  Radius 3 m  Cooldown 25 s" (labels and units from ui.json hud). A no-target ability has no
    // range (M4-V6d); one of radius 0 (a summon, M4-V7) has no radius either: "<description>\nCooldown 50 s".
    private static string AbilityTooltip(AbilityDef def, UiText ui)
    {
        string m = ui.Hud(HudText.Meters), sec = ui.Hud(HudText.Seconds);
        float cooldown = def.CooldownTicks / (float)SimConstants.TicksPerSecond;
        string range = AbilityCaster.IsNoTarget(def.Kind) ? "" : string.Create(CultureInfo.InvariantCulture, $"{ui.Hud(HudText.Range)} {def.Range:0.##} {m}  ");
        string radius = def.Radius > 0f ? string.Create(CultureInfo.InvariantCulture, $"{ui.Hud(HudText.Radius)} {def.Radius:0.##} {m}  ") : "";
        return string.Create(CultureInfo.InvariantCulture,
            $"{TooltipWrap.Wrap(def.Description)}\n{range}{radius}{ui.Hud(HudText.Cooldown)} {cooldown:0.##} {sec}");
    }

    // Greys each production button the sim would refuse now; touches a button only when its reason changed.
    private void Grey(World world, int building)
    {
        for (int i = 0; i < Cells; i++)
        {
            CardCommand c = _actions[i];
            if (c is not (CardCommand.Train or CardCommand.Research)) continue;
            int reason;
            if (c == CardCommand.Train)
            {
                world.CanTrain(SelectionController.LocalPlayer, building, _types[i], out TrainError e);
                reason = (int)e;
                ShowLimit(world, i);
            }
            else
            {
                const int p = SelectionController.LocalPlayer;
                int tech = _types[i];
                world.CanResearch(p, building, tech, out ResearchError e);
                // BUG-0126: "Researched" / "In a queue" over the sim's earlier "Locked" (a hall lost after it was queued).
                reason = (int)ProductionMenu.ShownResearchReason(e, world.HasTech(p, tech), ProductionMenu.IsTechQueued(world.Buildings, p, tech));
            }
            if (reason == _shownReason[i]) continue;
            _shownReason[i] = reason;
            bool ok = reason == 0;
            _buttons[i].Disabled = !ok;
            string cost = c == CardCommand.Train ? _unitCost[_types[i]] : _techCost[_types[i]];
            ShowReason(i, ok, ok ? cost : c == CardCommand.Train ? _ui.TrainText((TrainError)reason) : _ui.ResearchText((ResearchError)reason));
        }
    }

    // M8-V1: a train cell of a limited unit type shows "count / limit" (World.UnitLimit: the local player's live units of the
    // type plus those its queues will make, as the rule counts them), greyed or not; written only when the count changes. A
    // type without a limit shows nothing.
    private void ShowLimit(World world, int i)
    {
        int type = _types[i];
        int count = world.UnitLimit(SelectionController.LocalPlayer, type, out int n, out int limit) ? n : -1;
        if (count == _shownCount[i]) return;
        _shownCount[i] = count;
        string[] texts = (uint)type < (uint)_limitText.Length ? _limitText[type] : Array.Empty<string>();
        _limits[i].Text = count < 0 ? "" : (uint)count < (uint)texts.Length ? texts[count] : LimitText(count, limit);
    }

    // BUG-0126: a build-menu entry whose requirement is unmet is greyed with placement.requires ("Locked"), asked of the
    // sim's own rule (CanPlace at BuildMenu.NoAnchor: requires is checked before any map rule, so no flood runs). It stays
    // pressable: the press raises the ghost, red with the same reason, so the player sees what it needs.
    private void GreyPlaces(World world)
    {
        for (int i = 0; i < Cells; i++)
        {
            if (_actions[i] != CardCommand.Place) continue;
            world.CanPlace(SelectionController.LocalPlayer, _types[i], BuildMenu.NoAnchor, out PlacementError e);
            int reason = (int)BuildMenu.ShownPlaceReason(e);
            if (reason == _shownReason[i]) continue;
            _shownReason[i] = reason;
            bool ok = reason == 0;
            ShowReason(i, ok, ok ? _costText[_types[i]] : _ui.PlacementText((PlacementError)reason));
        }
    }

    // A greyed cell: the reason in red instead of the cost, name and hotkey dimmed (BUG-0123); a live one: the cost.
    private void ShowReason(int i, bool ok, string line)
    {
        _costs[i].Text = line;
        _costs[i].AddThemeColorOverride(FontColor, ok ? CostColor : ReasonColor);
        _names[i].Modulate = _hints[i].Modulate = ok ? Colors.White : Dimmed;
    }

    // "<description>\n<gold> G  <wood> W" plus "\nNeeds A, B" when the def requires anything (display names). The description
    // is pre-wrapped (TooltipWrap, BUG-1081); the cost and needs lines are not, so a requirement's name never splits.
    private string Tooltip(string description, FactionDef f, int gold, int wood, System.Collections.Immutable.ImmutableArray<string> requires, UiText ui)
    {
        string tip = string.Create(CultureInfo.InvariantCulture, $"{TooltipWrap.Wrap(description)}\n{f.GoldName} {gold}  {f.WoodName} {wood}");
        if (requires.IsDefaultOrEmpty) return tip;
        return $"{tip}\n{ui.Hud(HudText.Needs)} {RequirementNames(requires)}";
    }

    // "A, B": the display names of requirement ids (a tech's or a building's).
    private string RequirementNames(System.Collections.Immutable.ImmutableArray<string> requires)
    {
        var names = new string[requires.Length];
        for (int k = 0; k < names.Length; k++) names[k] = ProductionMenu.RequirementName(_data, requires[k]);
        return string.Join(", ", names);
    }

    /// <summary>Opens the basic (B) or advanced (V) build menu; only with a worker subgroup active.</summary>
    public bool OpenMenu(bool advanced)
    {
        if (ReadOnly || !_sel.ActiveSubgroupIsWorker || _sel.SelectedBuilding >= 0) return false;
        _ghost.End();
        _menu = advanced ? Mode.AdvancedMenu : Mode.BasicMenu;
        _sel.CancelTargeting();
        Sync();
        return true;
    }

    /// <summary>Closes the build menu and takes its ghost down.</summary>
    public void CloseMenu()
    {
        _ghost.End();
        _menu = Mode.None;
        if (_runner != null) Sync();
    }

    /// <summary>
    /// What a left click at <paramref name="screen"/> on the map does while the ghost is up: the anchor under the click
    /// (<see cref="BuildGhost.ResolveClick"/>, BUG-0109: not the last frame's drawn one) when green gets one <c>Build</c> per
    /// selected worker (<see cref="SelectionController.OrderBuild"/>, which plays the Command sound) and the menu closes
    /// unless <paramref name="shift"/> keeps the ghost for another; red, off the map or unresolved this frame: nothing (no
    /// sound). A Shift placement after the first of the same ghost is queued behind it, so the workers build them in turn.
    /// M6-V22 (Producer decision): the first Shift placement is queued, per worker, behind an order that ends (a walk, an
    /// attack, a build, a repair, orders already queued) and replaces idleness (<see cref="OrderPath.QueuesBehind"/>). M6-V23:
    /// it is queued behind a gather loop too; the sim (M6-S11) lets a worker walking out empty-handed, or with no drop-off
    /// standing, start it at once, and one working or loaded deliver first. A placement without Shift replaces whatever
    /// the worker does. Returns true if it placed.
    /// </summary>
    public bool GhostClick(bool shift, Vector2 screen)
    {
        if (!_ghost.Active || !_ghost.ResolveClick(screen, out int anchor)) return false;
        // BUG-0122: a Shift flood on the anchor just placed would queue copies that only join the same site.
        if (shift && _placed > 0 && anchor == _lastPlaced) return false;
        if (_sel.OrderBuild(_ghost.TypeId, anchor, queued: shift && _placed > 0, queueBehindEndingOrders: shift && _placed == 0) == 0) return false;
        _placed++;
        _lastPlaced = anchor;
        if (!shift) CloseMenu();
        return true;
    }

    /// <summary>The card's keys, seen before the selection controller's: a menu's grid keys and Esc, a site's Cancel, B / V on a worker card. True when the key was the card's.</summary>
    public bool HandleKey(InputEvent e)
    {
        if (_runner == null || ReadOnly || !e.IsPressed() || e.IsEcho()) return false;
        Sync();
        if (MenuOpen)
        {
            if (e.IsActionPressed("order_cancel"))
            {
                CloseMenu();
                return true;
            }
            for (int i = 0; i < Cells; i++)
            {
                if (!e.IsActionPressed(_cardActions[i])) continue;
                Press(i); // an empty cell does nothing, but the grid key is still the menu's
                return true;
            }
            return false;
        }
        if (_shown == Mode.Site && e.IsActionPressed(_cardActions[CancelCell]))
        {
            Press(CancelCell);
            return true;
        }
        if (_shown == Mode.Production)
        {
            // A production card owns the whole grid (docs/02 "Grid hotkeys"); a greyed or empty cell does nothing.
            for (int i = 0; i < Cells; i++)
            {
                if (!e.IsActionPressed(_cardActions[i])) continue;
                Press(i);
                return true;
            }
        }
        if (_shown is Mode.Units or Mode.Workers)
        {
            // The ability row's grid keys (M4-V6a); the other unit commands keep their own actions.
            for (int i = 0; i < Cells; i++)
            {
                if (_actions[i] != CardCommand.Ability || !e.IsActionPressed(_cardActions[i])) continue;
                Press(i);
                return true;
            }
        }
        if (_shown == Mode.Workers)
        {
            if (e.IsActionPressed("build_basic")) return OpenMenu(false);
            if (e.IsActionPressed("build_advanced")) return OpenMenu(true);
        }
        return false;
    }

    /// <summary>What a press of grid cell <paramref name="i"/>'s button does (also its key): the same call the command's key makes.</summary>
    public void Press(int i)
    {
        if ((uint)i >= Cells || _runner == null || ReadOnly) return;
        bool queued = Input.IsActionPressed(OrderQueue);
        switch (_actions[i])
        {
            case CardCommand.Move: _sel.BeginMove(); break;
            case CardCommand.AttackMove: _sel.BeginAttackMove(); break;
            case CardCommand.Stop:
                _sel.CancelTargeting();
                _sel.Order(CommandKind.Stop, null, queued);
                break;
            case CardCommand.Hold:
                _sel.CancelTargeting();
                _sel.Order(CommandKind.HoldPosition, null, queued);
                break;
            case CardCommand.BuildBasic: OpenMenu(false); break;
            case CardCommand.BuildAdvanced: OpenMenu(true); break;
            case CardCommand.Cancel: _sel.CancelSelectedSite(); break;
            case CardCommand.Place:
                _ghost.Begin(_types[i]);
                _placed = 0;
                _lastPlaced = -1;
                break;
            // Produce asks CanTrain / CanResearch again: a greyed press (its key) enqueues nothing and plays nothing.
            case CardCommand.Train: _sel.Produce(_types[i], isTech: false); break;
            case CardCommand.Research: _sel.Produce(_types[i], isTech: true); break;
            // BeginAbility asks the cooldowns again: a dimmed key press arms nothing.
            // A no-target (selfAura) ability casts here at once, Shift queuing it (M4-V6d).
            case CardCommand.Ability: _sel.BeginAbility(_types[i], queued); break;
        }
    }

    // Rewrites every cell for a new mode; the only place button texts change.
    private void Layout(Mode mode, int building)
    {
        _shown = mode;
        Layouts++;
        Array.Clear(_actions);
        Array.Fill(_types, -1);
        Array.Fill(_shownReason, -1);
        Array.Fill(_shownCount, -1);
        foreach (Label l in _limits) l.Text = "";
        _abilityType = -1;
        switch (mode)
        {
            case Mode.Units:
            case Mode.Workers:
                _abilityType = _sel.Subgroups.ActiveType;
                if ((uint)_abilityType < (uint)_data.Units.Length)
                {
                    System.Collections.Immutable.ImmutableArray<int> abilities = _data.Units[_abilityType].Abilities;
                    for (int k = 0; k < abilities.Length && k < Columns; k++)
                    {
                        _actions[k] = CardCommand.Ability;
                        _types[k] = abilities[k];
                    }
                }
                _actions[AttackCell] = CardCommand.AttackMove;
                _actions[StopCell] = CardCommand.Stop;
                _actions[HoldCell] = CardCommand.Hold;
                _actions[MoveCell] = CardCommand.Move;
                if (mode == Mode.Workers)
                {
                    _actions[AdvancedCell] = CardCommand.BuildAdvanced;
                    _actions[BasicCell] = CardCommand.BuildBasic;
                }
                break;
            case Mode.BasicMenu:
            case Mode.AdvancedMenu:
                int[] list = mode == Mode.BasicMenu ? _basic : _advanced;
                int n = mode == Mode.BasicMenu ? _basicCount : _advancedCount;
                for (int k = 0; k < n; k++)
                {
                    _actions[k] = CardCommand.Place;
                    _types[k] = list[k];
                }
                break;
            case Mode.Site:
                _actions[CancelCell] = CardCommand.Cancel;
                break;
            case Mode.Production:
                BuildingStore bs = _runner!.Simulation!.World.Buildings;
                _shownBuilding = building;
                _shownBuildingGen = bs.Generation[building];
                int count = ProductionMenu.Entries(_data, bs.TypeId[building], _entries);
                for (int k = 0; k < count; k++)
                {
                    _actions[k] = _entries[k].IsTech ? CardCommand.Research : CardCommand.Train;
                    _types[k] = _entries[k].TypeId;
                }
                break;
        }
        for (int i = 0; i < Cells; i++)
        {
            Button b = _buttons[i];
            CardCommand c = _actions[i];
            if (c == CardCommand.None)
            {
                b.Visible = false;
                continue;
            }
            if (c == CardCommand.Place)
            {
                BuildingDef def = _data.Buildings[_types[i]];
                _names[i].Text = def.DisplayName;
                SetNameSize(i, _placeNameSize[def.Id]);
                b.TooltipText = _tooltip[def.Id];
                _hints[i].Text = _gridKeys[i];
                _costs[i].Text = _costText[def.Id];
            }
            else if (c == CardCommand.Train)
            {
                UnitDef def = _data.Units[_types[i]];
                _names[i].Text = def.DisplayName;
                SetNameSize(i, _unitNameSize[def.Id]);
                b.TooltipText = _unitTip[def.Id];
                _hints[i].Text = _gridKeys[i];
                _costs[i].Text = _unitCost[def.Id];
            }
            else if (c == CardCommand.Research)
            {
                TechDef def = _data.Techs[_types[i]];
                _names[i].Text = def.DisplayName;
                SetNameSize(i, _techNameSize[def.Id]);
                b.TooltipText = _techTip[def.Id];
                _hints[i].Text = _gridKeys[i];
                _costs[i].Text = _techCost[def.Id];
            }
            else if (c == CardCommand.Ability)
            {
                AbilityDef def = _data.Abilities[_types[i]];
                _names[i].Text = def.DisplayName;
                SetNameSize(i, _abilityNameSize[def.Id]);
                b.TooltipText = _abilityTip[def.Id];
                _hints[i].Text = _gridKeys[i];
                _costs[i].Text = "";
            }
            else
            {
                _names[i].Text = _ui.CommandName(c);
                SetNameSize(i, NameFontSize);
                b.TooltipText = "";
                _hints[i].Text = CommandHintText(c);
                _costs[i].Text = "";
            }
            // Greying is per frame (Grey); a fresh layout starts enabled in the cost colour.
            b.Disabled = false;
            _costs[i].AddThemeColorOverride(FontColor, CostColor);
            _names[i].Modulate = _hints[i].Modulate = Colors.White;
            b.Visible = true;
        }
    }

    private void SetNameSize(int i, int size)
    {
        if (_nameSizeShown[i] == size) return;
        _names[i].AddThemeFontSizeOverride("font_size", size);
        _nameSizeShown[i] = size;
    }

    /// <summary>
    /// The largest font size from <see cref="NameFontSize"/> down to <see cref="NameMinFontSize"/> at which every word of
    /// <paramref name="text"/> fits the name label's width and the words wrap onto at most two lines (BUG-0122: at 12 px
    /// "Quartermaster's" is wider than the label, so word-smart wrapping broke it at the apostrophe). Measured once per
    /// name in <see cref="Init"/>.
    /// </summary>
    public int FitNameSize(string text)
    {
        Label l = _names[0];
        Font font = l.GetThemeFont("font");
        float width = l.Size.X - 2f;
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int size = NameFontSize; size > NameMinFontSize; size--)
        {
            float space = font.GetStringSize(" ", HorizontalAlignment.Left, -1, size).X;
            int lines = 1;
            float line = 0f;
            bool fits = true;
            foreach (string w in words)
            {
                float ww = font.GetStringSize(w, HorizontalAlignment.Left, -1, size).X;
                if (ww > width) { fits = false; break; }
                if (line == 0f) line = ww;
                else if (line + space + ww <= width) line += space + ww;
                else { lines++; line = ww; }
            }
            if (fits && lines <= 2) return size;
        }
        return NameMinFontSize;
    }

    // The key bound to an input action, as the keyboard labels it (rebinding-proof; not a C# literal).
    private static string KeyName(StringName action)
    {
        if (!InputMap.HasAction(action)) return "";
        foreach (InputEvent e in InputMap.ActionGetEvents(action))
        {
            if (e is not InputEventKey k) continue;
            return k.PhysicalKeycode == Key.None ? OS.GetKeycodeString(k.Keycode) : KeyMap.KeyName(k.PhysicalKeycode);
        }
        return "";
    }
}
