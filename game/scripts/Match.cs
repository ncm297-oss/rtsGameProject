using System;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Map;
using Rts.Sim.Replays;
using Rts.Sim.ViewApi;

namespace Rts.Game;

/// <summary>Root of Match.tscn: starts the sim and wires the views to it once data is loaded.</summary>
public partial class Match : Node3D
{
    private SimRunner _runner = null!;
    private int[] _defeatedAt = Array.Empty<int>();

    /// <summary>The <c>--bench</c> runner, or null for a normal run.</summary>
    public BenchRunner? Bench { get; private set; }

    /// <summary>The start bases placed by <see cref="Start"/> (Town Hall anchor and worker spots per player); null before it and under <c>--no-bases</c>.</summary>
    public StartBasePlan? Bases { get; private set; }

    /// <summary>The "Match over:" dev lines printed so far: one per <c>World.DefeatEvents</c> entry seen (M6-V4; M6-V2 counted building drops).</summary>
    public int MatchOverLines { get; private set; }

    /// <summary>The local player's result, latched the first tick it holds (M6-V4, <see cref="Outcome"/>'s rule); presentation state.</summary>
    public MatchOutcome Outcome { get; private set; }

    /// <summary>M6-V29: the draw countdown notice; null before the match is wired.</summary>
    public DrawNotice? DrawNotice { get; private set; }

    /// <summary>Raised once per match, after the tick that gave <see cref="Outcome"/> its value; the shell opens the banner on it.</summary>
    public event Action<MatchOutcome>? Ended;

    /// <summary>The running simulation; null before <see cref="Start"/>.</summary>
    public Simulation? Simulation => _runner?.Simulation;

    /// <summary>The seats the match was started with (one per player); empty before <see cref="Start"/>.</summary>
    /// <remarks>M6-V9: the seats as played (<see cref="SimRunner.PlayedSeats"/>), so a replay's AI seats show as AI though its sim runs them human.</remarks>
    public System.Collections.Immutable.ImmutableArray<PlayerSeat> Seats => _runner?.PlayedSeats ?? System.Collections.Immutable.ImmutableArray<PlayerSeat>.Empty;

    /// <summary>
    /// The match clock (<c>TickNumber</c>, ticks of 50 ms) when player <paramref name="player"/>'s defeat was seen: the end of the
    /// tick it fell in (<c>DefeatEvent.Tick</c> + 1); -1 while it stands or out of range. Presentation state for the stats screen.
    /// </summary>
    public int DefeatedAt(int player) => (uint)player < (uint)_defeatedAt.Length ? _defeatedAt[player] : -1;


    /// <summary>Army units per player this match asked for (<c>--units</c>; 0 from the menu and <c>--skirmish</c>, M6-V3).</summary>
    public int UnitsPerPlayer { get; private set; }

    /// <summary>Where the camera looked at the start (meters; the local army's centre, or with no army the local Town Hall).</summary>
    public System.Numerics.Vector2 StartFocus { get; private set; }

    /// <summary>Each player's colour (0xRRGGBB) every view draws it in (<see cref="PlayerColours"/>); empty before <see cref="Start"/>.</summary>
    public uint[] PlayerRgb { get; private set; } = Array.Empty<uint>();

    /// <summary>The dev-log line the match printed when it was wired (M6-V15, for tests): "Save loaded: ..." for a loaded match, "Match started: ..." for a new one (M6-V17), else "".</summary>
    public string StartLine { get; private set; } = "";

    /// <summary>
    /// BUG-1032 (M6-VH4): the dev-log line a new match prints when the map generator placed fewer forests or gold mines than
    /// asked (the setup offers up to 64 of each on every map size, and the 128 map fits only about 60 mines at the generator's
    /// spacing; docs/02 "Game flow" 2), else "".
    /// </summary>
    public string ShortfallLine { get; private set; } = "";

    /// <summary>M6-V18: the dev-log warning a new match gave when <c>--players</c> asked for more players than the map file's start locations (the players were capped), else "".</summary>
    public string MapPlayersWarning { get; private set; } = "";

    /// <summary>M6-V19: the dev-log warning a new match gave when <c>--map-size</c> asked for another side than the map file's (the file's side plays), else "".</summary>
    public string MapSizeWarning { get; private set; } = "";

    /// <summary>
    /// M6-V19 (BUG-1092): the dev-log warning a new match gave when the map file's cap left every kept player on one team
    /// (BUG-1066's rule, <see cref="LaunchOptions.IsOneTeam"/>, asked again over the capped players; the teams are dropped, a
    /// free-for-all), else "". <see cref="LaunchOptions.OneTeamWarning"/> is the same rule over the players asked.
    /// </summary>
    public string OneTeamWarning { get; private set; } = "";

    // M6-V19: the teams are dropped after the map cap (OneTeamWarning).
    private bool _dropTeams;

    /// <summary>Starting workers per player this match asked for (<c>--workers</c>, else <c>rules.json</c> <c>startingWorkers</c>).</summary>
    public int WorkersPerPlayer { get; private set; }

    public override void _Ready()
    {
        _runner = GetNode<SimRunner>("SimRunner");
    }

    /// <summary>Starts the match with loaded data and the command-line overrides.</summary>
    public void Start(GameData data, LaunchOptions options)
    {
        if (options.Seed is ulong seed) _runner.Seed = unchecked((long)seed);
        if (options.Speed is double speed) _runner.GameSpeed = speed;
        if (options.MapSize is int mapSize) _runner.MapSize = mapSize;
        _runner.Forests = options.Forests;
        _runner.GoldMines = options.Mines;
        _runner.Combat = !options.NoCombat;
        // M6-V5: --players seats that many players on as many generator start locations (free-for-all).
        if (options.Players is int players)
        {
            _runner.PlayerCount = players;
            _runner.StartLocations = players;
        }
        // M6-V18: a map file sets the side and caps the players at its start locations (the generator's counts are unused).
        _runner.MapId = "";
        if (MapFor(data, options.MapId) is MapDef mapFile)
        {
            _runner.MapId = mapFile.Key;
            _runner.MapSize = mapFile.Size;
            if (options.MapSize is int asked && asked != mapFile.Size)
            {
                MapSizeWarning = $"Ignoring --map-size {asked}: map '{mapFile.Key}' is {mapFile.Size} x {mapFile.Size}; playing {mapFile.Size}.";
                GD.PushWarning(MapSizeWarning);
            }
            if (_runner.PlayerCount > mapFile.Players)
            {
                MapPlayersWarning = $"Ignoring --players {_runner.PlayerCount}: map '{mapFile.Key}' has {mapFile.Players} start locations; playing {mapFile.Players} players.";
                GD.PushWarning(MapPlayersWarning);
                _runner.PlayerCount = mapFile.Players;
                _runner.StartLocations = mapFile.Players;
                // BUG-1092: LaunchOptions checked BUG-1066's one-team rule over the players asked; the cap can leave the kept ones
                // all on one team (a match that never ends), so the rule runs again over them.
                if (options.IsOneTeam(_runner.PlayerCount))
                {
                    OneTeamWarning = LaunchOptions.OneTeamText(_runner.PlayerCount, options.TeamOf(0));
                    GD.PushWarning(OneTeamWarning);
                    _dropTeams = true;
                }
            }
        }
        PickSeats(data, options);
        _runner.StartingResources = PresetFor(data, options.StartingResources);
        UnitsPerPlayer = options.UnitsPerPlayer;
        WorkersPerPlayer = options.NoBases ? 0 : options.Workers ?? data.Rules.StartingWorkers;
        // The start workers come on top of the armies (the bench keeps its 100 / 1,000 a side), so the store grows past 2,000 when needed.
        _runner.UnitCapacity = Math.Max(_runner.UnitCapacity, _runner.PlayerCount * (options.UnitsPerPlayer + WorkersPerPlayer));
        _runner.Start(data);
        Wire(data, options, null, loaded: false);
    }

    /// <summary>The save file a loaded match resumed (M6-V14), or null for a match started fresh or a replay.</summary>
    public string? SavePath { get; private set; }

    /// <summary>True for a match resumed from a save (M6-V14): it is not recorded (the recorder attaches at tick 0 only).</summary>
    public bool IsLoaded => SavePath != null;

    /// <summary>
    /// Resumes a loaded match (M6-V14): the runner takes <paramref name="sim"/> (<see cref="SimRunner.StartLoaded"/>; read by
    /// <see cref="Simulation.TryLoad"/> from <paramref name="path"/>), then the views, HUD and input are wired fresh as for a
    /// live match (the camera on the local player's first building, no selection, the local fog), with no army or base
    /// spawned (they are in the save) and the colours from the slot order. Of <paramref name="options"/> only the view's flags
    /// count (<c>--speed</c>, <c>--no-fog</c>, <c>--no-hud</c>, <c>--mute</c>, colours ...).
    /// </summary>
    public void StartLoaded(GameData data, Simulation sim, LaunchOptions options, string path)
    {
        if (options.Speed is double speed) _runner.GameSpeed = speed;
        _runner.StartLoaded(sim);
        SavePath = path;
        UnitsPerPlayer = 0;
        WorkersPerPlayer = 0;
        Wire(data, options, null, loaded: true);
    }

    /// <summary>The file a replay match plays (M6-V9), or null for a live match.</summary>
    public string? ReplayPath { get; private set; }

    /// <summary>True for a replay playback match (M6-V9): the sim plays a recording and no order reaches it.</summary>
    public bool IsPlayback => _runner?.Playback != null;

    /// <summary>
    /// Starts a replay playback match (M6-V9): the runner plays <paramref name="replay"/> (<see cref="SimRunner.StartPlayback"/>;
    /// its refusal code is returned and nothing is wired), then the views are wired as for a live match, with no army or base
    /// spawned (the recording's own commands make them), the selection's orders off and the command card greyed. Of
    /// <paramref name="options"/> only the view's flags count (<c>--speed</c>, <c>--no-fog</c>, <c>--no-hud</c>, <c>--mute</c>, colours ...).
    /// </summary>
    public ReplayError StartReplay(GameData data, Replay replay, LaunchOptions options, string path)
    {
        if (options.Speed is double speed) _runner.GameSpeed = speed;
        ReplayError refused = _runner.StartPlayback(data, replay);
        if (refused != ReplayError.None) return refused;
        ReplayPath = path;
        UnitsPerPlayer = 0;
        WorkersPerPlayer = 0;
        Wire(data, options, replay, loaded: false);
        return ReplayError.None;
    }

    // The views, HUD and input wired to the runner's new sim; a new live match (replay null, not loaded) also enqueues its
    // armies and bases.
    private void Wire(GameData data, LaunchOptions options, Replay? replay, bool loaded)
    {
        bool live = replay == null;
        bool fresh = live && !loaded;
        Simulation sim = _runner.Simulation!;
        _defeatedAt = new int[sim.World.Config.PlayerCount];
        Array.Fill(_defeatedAt, -1);
        _runner.Ticked += OnTicked;

        Heightmap map = sim.World.Heightmap;
        // The local player's fog (M4-V4): bound before the views, whose materials and hide rule read it.
        var fog = GetNode<FogOfWar>("World3D/FogOfWar");
        fog.Bind(sim.World, SelectionController.LocalPlayer, enabled: !options.NoFog);
        fog.Runner = _runner;
        GetNode<TerrainView>("World3D/TerrainView").Build(map, fog);
        var props = GetNode<PropsView>("World3D/PropsView");
        props.Bind(data, sim.World.Resources.Capacity, fog);
        props.Runner = _runner;
        props.Sync(sim.World);

        var camera = GetNode<RtsCamera>("RtsCamera");
        camera.SetMap(map.Width, map.Height);
        // Scripted runs: the mouse must not move the shot or the benchmark.
        camera.EdgePanEnabled = options.ScreenshotPath == null && options.BenchSeconds == null;
        if (options.Vsync is bool vsync && DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetVsyncMode(vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);

        uint[] playerRgb = PlayerRgb = PlayerColours(data, sim.World, options, UiText.Shared);
        var units = GetNode<UnitViews>("World3D/UnitViews");
        units.Bind(data, sim.World.Units.Capacity, playerRgb);
        units.Runner = _runner;
        units.Fog = fog;
        units.Camera = camera;
        // M8-V1 (BUG-2012): one look before the first tick, so the hidden record (HidAtLastLook) holds the start, loaded or
        // replayed state: the runner is processed before the views, and a hidden enemy dying on the first frame's ticks
        // would otherwise leave a corpse.
        units.Sync(sim.World, (float)_runner.Alpha);

        var buildings = GetNode<BuildingViews>("World3D/BuildingViews");
        buildings.Bind(data, sim.World.Buildings.Capacity, playerRgb);
        buildings.Runner = _runner;
        buildings.Fog = fog;
        buildings.Camera = camera; // M6-VH9 (BUG-1631): a tall building's bar stays on screen at the closest zoom
        var combat = GetNode<CombatViews>("World3D/CombatViews");
        combat.Fog = fog;
        combat.MaxHp = units.MaxHp; // one max-hp fill a frame for the bars and the hit flash (BUG-0490)
        combat.OverlayLines = units.OverlayLines; // M6-VH8: over a model's head, not its capsule's top
        combat.Units = units; // M6-V35: a dead machine leaves a wreck of its own model
        combat.Bind(data, sim.World.Units.Capacity, playerRgb);
        combat.Runner = _runner;
        combat.Camera = camera;
        var shots = GetNode<ProjectileViews>("World3D/ProjectileViews");
        shots.Bind(data, sim.World.Projectiles.Capacity, playerRgb);
        shots.BuildingShotHeights = buildings.ShotHeights; // M6-V28: a tower drawn as a model shoots from the drawn tower
        shots.Runner = _runner;
        shots.Fog = fog;
        shots.Units = units; // M6-V35: a Catapult's stone leaves from its bucket

        Sfx.SetMuted(options.Mute);
        var selection = GetNode<SelectionController>("SelectionController");
        selection.OrdersEnabled = live; // M6-V9: no order of any kind reaches a replay's sim
        selection.Init(_runner, camera, GetNode<SelectionRings>("World3D/SelectionRings"), GetNode<Sfx>("Sfx"));
        selection.Outline = GetNode<BuildingOutline>("World3D/BuildingOutline");
        selection.Fog = fog;
        selection.Buildings = buildings; // M6-VH9 (BUG-1630): clicks follow each building's drawn height
        GetNode<RallyMarker>("World3D/RallyMarker").Init(_runner, selection);
        var targetRing = GetNode<TargetRing>("World3D/TargetRing");
        targetRing.Init(_runner);
        targetRing.Fog = fog;
        selection.TargetRing = targetRing;
        // M6-V22: the selected units' queued orders, drawn as the rally line is (fog-filtered Attack targets).
        var orderPaths = GetNode<OrderPathView>("World3D/OrderPaths");
        orderPaths.Init(_runner, selection);
        orderPaths.Fog = fog;
        orderPaths.Camera = camera; // M6-VH8: markers and lines sized by the zoom
        var abilityViews = GetNode<AbilityViews>("World3D/AbilityViews");
        abilityViews.Fog = fog;
        abilityViews.Camera = camera;
        abilityViews.OverlayLines = units.OverlayLines; // M6-VH8: as the hp bars
        abilityViews.Bind(data, sim.World.Units.Capacity, _runner, selection, playerRgb: playerRgb, zoneCapacity: sim.World.Zones.Capacity);
        abilityViews.Sound = GetNode<Sfx>("Sfx"); // M5-V1: the lost-cast sound
        abilityViews.CuesEnabled = live; // M6-VH10 (BUG-1710): no lost-cast cue in a replay, as the order notices below
        // M6-V27 (Request 58): the local player's dropped queued orders, the Refused sound and a line over the unit; words as
        // the lost cast's (none without the HUD or ui.json); nothing in a replay.
        var notices = GetNode<OrderNoticeView>("World3D/OrderNotices");
        notices.Camera = camera;
        notices.Sound = GetNode<Sfx>("Sfx");
        notices.Init(_runner, data, units.OverlayLines, options.NoHud ? null : UiText.Shared, SelectionController.LocalPlayer, enabled: live);

        // M6-V3: no army (the menu's match, --skirmish, --units 0) spawns none; the bases are planned exactly as with one
        // (StartBase.Plan stands a one-unit block in for an empty one).
        System.Numerics.Vector2[][] blocks = Array.Empty<System.Numerics.Vector2[]>();
        System.Numerics.Vector2 focus;
        if (!live) focus = ReplayFocus(sim, replay!); // M6-V9: the recording's commands spawn everything
        else if (loaded) focus = LoadedFocus(sim.World, SelectionController.LocalPlayer); // M6-V14: everything is in the save
        else if (options.UnitsPerPlayer > 0) blocks = SpawnArmies(sim, options.UnitsPerPlayer, out focus);
        else
        {
            blocks = new System.Numerics.Vector2[sim.World.Config.PlayerCount][]; // M6-V5: a base per player (it was two at most)
            for (int p = 0; p < blocks.Length; p++) blocks[p] = Array.Empty<System.Numerics.Vector2>();
            focus = new System.Numerics.Vector2(sim.World.NavGrid.Width, sim.World.NavGrid.Height) * MapConstants.CellSize / 2;
        }
        if (fresh)
        {
            Bases = options.NoBases ? null : SpawnBases(sim, blocks, WorkersPerPlayer, out _);
            // No army: look at player 0's Town Hall instead of the map centre.
            if (options.UnitsPerPlayer == 0 && Bases != null && Bases.HallAnchor[0] >= 0)
                focus = StartBase.FootprintCenter(sim.World.NavGrid, data.Buildings[Bases.HallType[0]], Bases.HallAnchor[0]);
        }
        camera.SetFocus(focus.X, focus.Y);
        StartFocus = camera.Focus;
        if (options.Zoom is float zoom) camera.SetZoom(zoom);

        var hud = GetNode<CanvasLayer>("Hud");
        hud.Visible = !options.NoHud;
        Minimap? minimap = null;
        if (!options.NoHud)
        {
            minimap = hud.GetNode<Minimap>("Minimap");
            minimap.Fog = fog;
            minimap.Init(_runner, camera, selection, playerRgb);
            // Resource names come from the local player's faction data (CLAUDE.md rule 8).
            FactionDef local = data.Factions[sim.World.FactionOf(SelectionController.LocalPlayer)];
            UiText? ui = UiText.Shared;
            // M5-V1: the words over a lost cast's caster are HUD text (none without the HUD or ui.json).
            abilityViews.CastLostText = ui?.Hud(HudText.CastLost) ?? "";
            hud.GetNode<ResourceBar>("ResourceBar").Init(_runner, SelectionController.LocalPlayer, local.GoldName, local.WoodName, ui?.Hud(HudText.Pop) ?? "",
                ui?.Hud(HudText.Kills) ?? "", ui?.Hud(HudText.Losses) ?? "");
            // The card's and panel's labels and menus are view data (ui.json); without them they stay hidden and the errors are logged.
            var card = hud.GetNode<CommandCard>("CommandCard");
            var panel = hud.GetNode<SelectionPanel>("SelectionPanel");
            if (ui != null)
            {
                var ghost = GetNode<BuildGhost>("World3D/BuildGhost");
                ghost.Init(_runner, camera, ui, SelectionController.LocalPlayer);
                card.ReadOnly = !live; // M6-V9: the card follows the selection, greyed
                card.Init(_runner, selection, ghost, ui);
                panel.Init(_runner, selection, ui);
            }
            else
            {
                card.Visible = false;
                panel.Visible = false;
            }
            hud.GetNode<ProductionQueueStrip>("QueueStrip").Init(_runner, selection);
            // BUG-0830: a replay is marked on screen (load.playing), so playback doesn't pass for a match ignoring its orders.
            if (!live && ui != null) hud.AddChild(ReplayMark(ui.LoadGame(LoadText.Playing)));
        }

        // M6-V12: the sounds of what the player sees and of their own production, and the attack alerts (text, ping, sound, Space).
        var sfx = GetNode<Sfx>("Sfx");
        GetNode<SoundCues>("SoundCues").Init(_runner, sfx, camera, fog, units, SelectionController.LocalPlayer);
        GetNode<AlertHud>("Alerts").Init(_runner, camera, sfx, minimap, options.NoHud ? null : hud, UiText.Shared, SelectionController.LocalPlayer);
        // M6-V29: the draw countdown under the alert text while the sim's draw clock runs (live, loaded and replayed alike).
        DrawNotice = new DrawNotice { Name = "DrawNotice" };
        AddChild(DrawNotice);
        DrawNotice.Init(_runner, options.NoHud ? null : hud, UiText.Shared);

        GetNode<DebugOverlay>("DebugOverlay").Init(_runner, selection, camera,
            GetNode<NavOverlayView>("World3D/NavOverlay"), GetNode<FlowArrowsView>("World3D/FlowArrows"), options.DebugOverlay);
        var shot = GetNode<Screenshotter>("Screenshotter");
        shot.Arm(options.ScreenshotPath, options.ScreenshotAfter, quitAfter: options.BenchSeconds == null);
        if (options.BenchSeconds is double benchSeconds)
        {
            Bench = new BenchRunner { Name = "BenchRunner" };
            AddChild(Bench);
            Bench.Init(_runner, selection, camera, minimap, shot, benchSeconds, camera.Zoom);
        }
        // The seed printed is the one the sim uses (BUG-0041: the long export printed 2^64-1 as -1).
        ResourcePlacement placed = sim.World.ResourcePlacement;
        if (!live)
        {
            GD.Print($"Replay started: {ReplayPath}, seed {replay!.Seed}, map {map.Width} x {map.Height}, {replay.TickCount} ticks, " +
                $"{replay.Commands.Length} commands, {replay.Checkpoints.Length} checkpoints, starting resources {replay.StartingResources}{MapText(replay.MapId)}, seats {SeatsText(data, _runner.PlayedSeats)}");
            return;
        }
        if (loaded)
        {
            StartLine = $"Save loaded: {SavePath}, seed {unchecked((ulong)_runner.Seed)}, map {map.Width} x {map.Height}, tick {sim.TickNumber}, " +
                $"speed {_runner.GameSpeed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}x, starting resources {sim.World.Config.StartingResources}{MapText(sim.World.Config.MapId)}, seats {SeatsText(data, _runner.Seats)}, not recorded";
            GD.Print(StartLine);
            return;
        }
        // M6-V17: the preset by its data id (the dev log is not player-facing text), read from the sim's config.
        StartLine = $"Match started: seed {unchecked((ulong)_runner.Seed)}, map {map.Width} x {map.Height}, " +
            $"speed {_runner.GameSpeed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}x, {options.UnitsPerPlayer} units per player, " +
            $"forests {placed.Forests} trees {placed.Trees} mines {placed.Mines}, " +
            $"town halls {Halls(Bases)}, {WorkersPerPlayer} workers per player, starting resources {sim.World.Config.StartingResources}{MapText(sim.World.Config.MapId)}" +
            (options.NoCombat ? ", combat off" : "") + (options.NoFog ? ", fog not drawn" : "") +
            $", seats {SeatsText(data, _runner.Seats)}";
        GD.Print(StartLine);
        MapGenParams asked = sim.World.Config.Map;
        // M6-V18: a map file's counts are its own (the generator's asked-for counts are unused), so there is nothing to fall short of.
        if (sim.World.Config.MapId.Length == 0 && (placed.Forests < asked.Forests || placed.Mines < asked.GoldMines))
        {
            ShortfallLine = $"Map generator: placed {placed.Forests} of {asked.Forests} forests and {placed.Mines} of {asked.GoldMines} gold mines asked " +
                $"(the {map.Width} x {map.Height} map has no more room at the generator's spacing, {asked.MineSpacing.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} m between mines)";
            GD.Print(ShortfallLine);
        }
    }

    /// <summary>
    /// Where a replay's camera starts (M6-V9): the footprint centre of player 0's first logged <c>SpawnBuilding</c> (its start
    /// Town Hall, as a live match looks at it), else the map centre. Read from the log: the hall stands only after tick 1.
    /// </summary>
    public static System.Numerics.Vector2 ReplayFocus(Simulation sim, Replay replay)
    {
        NavGrid g = sim.World.NavGrid;
        foreach (Command c in replay.Commands)
        {
            if (c.Kind != CommandKind.SpawnBuilding || c.Player != SelectionController.LocalPlayer || (uint)c.TypeId >= (uint)sim.World.Data.Buildings.Length) continue;
            int x = (int)(c.Position.X / MapConstants.CellSize), y = (int)(c.Position.Y / MapConstants.CellSize);
            if (!g.InBounds(x, y)) break;
            return StartBase.FootprintCenter(g, sim.World.Data.Buildings[c.TypeId], y * g.Width + x);
        }
        return new System.Numerics.Vector2(g.Width, g.Height) * MapConstants.CellSize / 2;
    }

    /// <summary>
    /// Where a loaded match's camera starts (M6-V14): the footprint centre of <paramref name="player"/>'s lowest-slot live
    /// building (the start Town Hall while it stands), else the centre of its live units, else the centre of a Town Hall
    /// footprint centred on its start location (BUG-1002 item 2: a save made at tick 0 holds the start bases as queued
    /// commands, and <see cref="StartBase.Plan"/> centres the hall there), else the map centre.
    /// </summary>
    public static System.Numerics.Vector2 LoadedFocus(World w, int player)
    {
        NavGrid g = w.NavGrid;
        var b = w.Buildings;
        for (int i = 0; i < b.Capacity; i++)
            if (b.Alive[i] && b.Owner[i] == player && (uint)b.TypeId[i] < (uint)w.Data.Buildings.Length)
                return StartBase.FootprintCenter(g, w.Data.Buildings[b.TypeId[i]], b.Cell[i]);
        var sum = System.Numerics.Vector2.Zero;
        int n = 0;
        for (int i = 0; i < w.Units.Capacity; i++)
        {
            if (!w.Units.Alive[i] || w.Units.Owner[i] != player) continue;
            sum += w.Units.Position[i];
            n++;
        }
        if (n > 0) return sum / n;
        ReadOnlySpan<StartLocation> starts = w.StartLocations;
        if ((uint)player < (uint)starts.Length && (uint)starts[player].Cell < (uint)(g.Width * g.Height))
        {
            int cx = starts[player].Cell % g.Width, cy = starts[player].Cell / g.Width;
            // Where StartBase.Plan centres the hall: the hall's footprint on the location (the queued hall stands there
            // unless a start unit is in the way).
            int hallType = StartBase.BuildingOfSlot(w.Data, w.FactionOf(player), BuildingSlot.TownHall);
            if (hallType >= 0)
            {
                BuildingDef hall = w.Data.Buildings[hallType];
                int sx = cx - hall.FootprintWidth / 2, sy = cy - hall.FootprintHeight / 2;
                if (sx >= 0 && sy >= 0 && sx + hall.FootprintWidth <= g.Width && sy + hall.FootprintHeight <= g.Height)
                    return StartBase.FootprintCenter(g, hall, sy * g.Width + sx);
            }
            return g.CellCenter(cx, cy);
        }
        return new System.Numerics.Vector2(g.Width, g.Height) * MapConstants.CellSize / 2;
    }

    /// <summary>
    /// Each player's colour (M6-V3, docs/02 "Game flow" 2): slot p's <c>--colour</c> pick (the setup's colour list), else
    /// colour p, from <paramref name="ui"/>'s table (<see cref="UiText.ColourRgb"/>); players past the table wrap round it.
    /// Without <c>ui.json</c> a player takes its seat's faction's <c>PrimaryColor</c>, as before M6-V3. The one colour source:
    /// every view (units, buildings, ghosts, corpses, shots, zone rims, minimap dots) is bound with this array.
    /// </summary>
    public static uint[] PlayerColours(GameData data, World world, LaunchOptions options, UiText? ui)
    {
        var rgb = new uint[world.Config.PlayerCount];
        for (int p = 0; p < rgb.Length; p++)
            rgb[p] = ui != null ? ui.ColourRgb(options.ColourIndex(p) ?? p % UiText.ColourCount) : data.Factions[world.FactionOf(p)].PrimaryColor;
        return rgb;
    }

    // M6-V4: after every tick (several a frame at speed), read-only. Each DefeatEvent prints the dev line and stamps the stats'
    // defeat time; then the local result, latched (ResultFor): Draw when the match was drawn (M6-V29) or is over with nobody
    // standing, else Defeat the moment the local player's side is out (others may stand on), else Victory when the match is
    // over. M6-V16: the side is the local player and its allies, so a local player out while an ally fights on gets no banner yet.
    private void OnTicked(Simulation sim)
    {
        World w = sim.World;
        foreach (DefeatEvent e in w.DefeatEvents)
        {
            if ((uint)e.Player < (uint)_defeatedAt.Length) _defeatedAt[e.Player] = e.Tick + 1;
            MatchOverLines++;
            GD.Print($"Match over: player {e.Player} is defeated (tick {sim.TickNumber})"); // the sim's rule decides why (M5-4b, M5-4e)
        }
        if (Outcome != MatchOutcome.None) return;
        MatchOutcome now = ResultFor(w, SelectionController.LocalPlayer);
        if (now == MatchOutcome.None) return;
        Outcome = now;
        Ended?.Invoke(now);
    }

    /// <summary>
    /// The local result the sim's state gives now (<see cref="Outcome"/>'s rule, unlatched): Draw, Defeat, Victory or None.
    /// M6-V16 (docs/02 "Game flow" 4, the banner speaks for the local player's side): Draw when the match is over and nobody
    /// stands; Defeat once the local player is defeated and no ally of it stands (in a free-for-all: the moment it is defeated,
    /// as before); Victory when the match is over and its side stands, even if the local player itself fell earlier; else None
    /// (the local player out while an ally fights on: no banner yet).
    /// M6-V29 (docs/02 "Game flow" 4, Producer ruling 2026-11-26): <c>World.MatchDrawn</c> is read before any winner: a drawn
    /// match is Draw for a side that stands (the local player or an ally of it) and stays Defeat for a side that is out; it is
    /// never Victory. Read from the sim's state only, so a live, a loaded and a replayed match give the same answer.
    /// M6-VH10 (BUG-1790, docs/01 2026-11-26 0207 ACCEPT (2)): a drawn match with exactly two sides is Draw for both, whoever
    /// is out now: the sim draws only while two sides stand, so with two sides a side that is out fell after the draw (a
    /// draw is final).
    /// M6-VH12 (BUG-1790, any number of sides): the sim records which seats stood at the draw (<c>World.StoodAtDraw</c>, saved,
    /// M6-S18), so a drawn match is Draw for a side any of whose seats stood at it, whoever is out now, and Defeat only for a
    /// side that is out and had fallen before the draw. The two-sided rule above is the same answer read from that record.
    /// </summary>
    public static MatchOutcome ResultFor(World w, int local)
    {
        bool sideOut = w.IsDefeated(local) && !AllyStands(w, local);
        if (w.MatchDrawn) return sideOut && !SideStoodAtDraw(w, local) ? MatchOutcome.Defeat : MatchOutcome.Draw;
        bool over = w.MatchOver;
        if (over && Standing(w) == 0) return MatchOutcome.Draw;
        if (sideOut) return MatchOutcome.Defeat;
        return over ? MatchOutcome.Victory : MatchOutcome.None;
    }

    // M6-VH12 (BUG-1790): `local` or an ally of it stood at the draw (the sim's record, true for good once drawn).
    private static bool SideStoodAtDraw(World w, int local)
    {
        for (int p = 0; p < w.Config.PlayerCount; p++)
            if ((p == local || w.AreAllied(local, p)) && w.StoodAtDraw(p)) return true;
        return false;
    }

    // An ally of `local` (another player on its team) that ever built and still stands: the side is not out yet.
    private static bool AllyStands(World w, int local)
    {
        for (int p = 0; p < w.Config.PlayerCount; p++)
            if (p != local && w.AreAllied(local, p) && w.EverBuilt(p) && !w.IsDefeated(p)) return true;
        return false;
    }

    /// <summary>
    /// M6-VH10: the sides among the players that ever built (a side is a team, or a team-0 player alone, as the sim's
    /// <c>MatchOver</c> and draw rule count them: two players on one side are allied); defeated players count.
    /// </summary>
    public static int SidesThatBuilt(World w)
    {
        int sides = 0;
        for (int p = 0; p < w.Config.PlayerCount; p++)
        {
            if (!w.EverBuilt(p)) continue;
            bool seen = false;
            for (int q = 0; q < p && !seen; q++) seen = w.EverBuilt(q) && w.AreAllied(p, q);
            if (!seen) sides++;
        }
        return sides;
    }

    // Players that ever built and still stand (the sim's MatchOver counts the same ones).
    private static int Standing(World w)
    {
        int n = 0;
        for (int p = 0; p < w.Config.PlayerCount; p++)
            if (w.EverBuilt(p) && !w.IsDefeated(p)) n++;
        return n;
    }

    /// <summary>
    /// M6-V17: the preset a new match plays for <c>--resources</c>' <paramref name="id"/>: it when the data has it (<c>rules.json</c>
    /// <c>startingResources</c>), else <c>standard</c>; an id the data lacks is warned about like any bad flag value and the
    /// match still starts. Null (no flag) is <c>standard</c>.
    /// </summary>
    public static string PresetFor(GameData data, string? id)
    {
        if (id == null || id == StartingResourcesDef.StandardId) return StartingResourcesDef.StandardId;
        if (data.Rules.FindStartingResources(id) >= 0) return id;
        GD.PushWarning($"Ignoring --resources with bad or missing value '{id}': the data has no such starting-resources preset; playing {StartingResourcesDef.StandardId}.");
        return StartingResourcesDef.StandardId;
    }

    /// <summary>
    /// M6-V18: the map file a new match plays for <c>--map</c>'s <paramref name="id"/>: the data's map with that id, else null
    /// (a generated map); an id the data lacks is warned about like any bad flag value and the match still starts, on a
    /// generated map. Null (no flag) is a generated map.
    /// </summary>
    public static MapDef? MapFor(GameData data, string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        int m = data.FindMap(id);
        if (m >= 0) return data.Maps[m];
        GD.PushWarning($"Ignoring --map with bad or missing value '{id}': the data has no such map; playing a generated map.");
        return null;
    }

    // M6-V18: the dev log's map file (its data id), or nothing for a generated map, whose lines read as before.
    private static string MapText(string mapId) => mapId.Length > 0 ? $", map file {mapId}" : "";

    // M6-V2: the setup's (or --faction / --ai's) picks into the runner's seats. An id the data lacks, or an AI seat whose faction
    // has no ai.json (SimConfig.Validate would throw), is refused with a warning like any bad flag value; the match still starts.
    // M6-V5: every slot (2-4), one AI difficulty per slot past the first.
    private void PickSeats(GameData data, LaunchOptions options)
    {
        for (int slot = 0; slot < LaunchOptions.SlotCount; slot++)
        {
            _runner.SlotFactions[slot] = -1;
            if (options.FactionId(slot) is not string id) continue;
            int faction = data.FindFaction(id);
            if (faction >= 0) _runner.SlotFactions[slot] = faction;
            else GD.PushWarning($"Ignoring --faction with bad or missing value '{slot + 1} {id}'.");
        }
        for (int slot = 0; slot < LaunchOptions.SlotCount; slot++) _runner.SlotTeams[slot] = _dropTeams ? 0 : options.TeamOf(slot); // M6-V16; M6-V19: none after BUG-1092's check
        for (int slot = 0; slot < LaunchOptions.SlotCount; slot++)
        {
            AiDifficulty? ai = _runner.SlotAi[slot] = options.AiOf(slot);
            if (ai == null || slot >= _runner.PlayerCount) continue;
            int f = _runner.SlotFactions[slot] >= 0 ? _runner.SlotFactions[slot] : data.Factions.Length > 0 ? slot % data.Factions.Length : -1;
            if (f < 0 || f >= data.Ai.Length || data.Ai[f] == null)
            {
                GD.PushWarning($"Ignoring --ai: faction {f} has no ai.json; player {slot} stays human.");
                _runner.SlotAi[slot] = null;
            }
        }
    }

    /// <summary>Enqueues each player's start army in its <see cref="StartLayout"/> block; returns each player's block, and player 0's block centre (meters) in <paramref name="focus"/>.</summary>
    /// <remarks>
    /// Each player spawns its seat's faction's roster (<c>World.FactionOf</c>, M6-V2) round-robin. The units appear on the sim's next tick.
    /// </remarks>
    private static System.Numerics.Vector2[][] SpawnArmies(Simulation sim, int perPlayer, out System.Numerics.Vector2 focus)
    {
        GameData data = sim.World.Data;
        NavGrid grid = sim.World.NavGrid;
        focus = new System.Numerics.Vector2(grid.Width, grid.Height) * MapConstants.CellSize / 2;
        int players = sim.World.Config.PlayerCount;
        var blocks = new System.Numerics.Vector2[players][];
        for (int p = 0; p < players; p++)
        {
            // Two dev start blocks, west and east; a third or fourth player (M6-V5) gets its base and no dev army.
            if (p >= 2)
            {
                blocks[p] = Array.Empty<System.Numerics.Vector2>();
                GD.PushWarning($"Player {p}: the dev start army has two blocks (west and east); no army past two players.");
                continue;
            }
            FactionDef faction = data.Factions[sim.World.FactionOf(p)];
            float maxRadius = 0f;
            foreach (int t in faction.Units) maxRadius = Math.Max(maxRadius, data.Units[t].Radius);
            System.Numerics.Vector2[] spots = blocks[p] = StartLayout.Block(grid, perPlayer, west: p == 0, maxRadius);
            if (spots.Length < perPlayer)
                GD.PushWarning($"Player {p}: only {spots.Length} of {perPlayer} start positions fit.");
            var sum = System.Numerics.Vector2.Zero;
            for (int k = 0; k < spots.Length; k++)
            {
                sim.Enqueue(Command.SpawnUnit(p, faction.Units[k % faction.Units.Length], spots[k]));
                sum += spots[k];
            }
            if (p == 0 && spots.Length > 0) focus = sum / spots.Length;
        }
        return blocks;
    }

    /// <summary>
    /// Enqueues each player's start base after its army (M3-V1, docs/02 "Economy" starting state): a finished Town Hall
    /// (the faction's <c>town_hall</c> slot, through the dev <c>SpawnBuilding</c>) on the <see cref="StartBase"/> spot
    /// beside its block, then <paramref name="workers"/> of its <c>worker</c> slot round it. A player with no spot gets one
    /// warning and no base; the match runs on. Returns the plan; <paramref name="warnings"/> counts the players skipped.
    /// </summary>
    /// <remarks>Commands apply in (player, sequence) order next tick, so the hall sees its own army in place; the plan keeps clear of every army cell.</remarks>
    public static StartBasePlan SpawnBases(Simulation sim, System.Numerics.Vector2[][] blocks, int workers, out int warnings)
    {
        World world = sim.World;
        float maxRadius = 0f;
        foreach (UnitDef def in world.Data.Units) maxRadius = Math.Max(maxRadius, def.Radius);
        var factions = new int[blocks.Length];
        for (int p = 0; p < factions.Length; p++) factions[p] = world.FactionOf(p);
        StartBasePlan plan = StartBase.Plan(world.NavGrid, world.Data, world.Buildings, world.Resources.Alive, world.Resources.TypeId,
            world.Resources.Cell, factions, blocks, workers, maxRadius);
        NavGrid g = world.NavGrid;
        warnings = 0;
        for (int p = 0; p < blocks.Length; p++)
        {
            int anchor = plan.HallAnchor[p];
            if (anchor < 0)
            {
                warnings++;
                GD.PushWarning($"Player {p}: no open spot for a Town Hall beside the start block; no Town Hall or workers.");
                continue;
            }
            sim.Enqueue(Command.SpawnBuilding(p, plan.HallType[p], g.CellCenter(anchor % g.Width, anchor / g.Width)));
            foreach (System.Numerics.Vector2 spot in plan.Workers[p]) sim.Enqueue(Command.SpawnUnit(p, plan.WorkerType[p], spot));
            if (plan.Workers[p].Length < workers)
                GD.PushWarning($"Player {p}: only {plan.Workers[p].Length} of {workers} workers fit beside the Town Hall.");
        }
        return plan;
    }

    // The playback mark (BUG-0830): a label at the top centre of the HUD, clear of the resource bar (top right) and the debug label.
    private static Label ReplayMark(string text)
    {
        var mark = new Label { Name = "ReplayMark", Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        mark.AddThemeFontSizeOverride("font_size", 22);
        mark.AddThemeColorOverride("font_color", new Color(1f, 0.93f, 0.75f));
        mark.AddThemeColorOverride("font_outline_color", Colors.Black);
        mark.AddThemeConstantOverride("outline_size", 4);
        mark.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        mark.OffsetLeft = -120f;
        mark.OffsetRight = 120f;
        mark.OffsetTop = 8f;
        mark.OffsetBottom = 40f;
        return mark;
    }

    // "malazan human, whirlwind ai hard": the dev log's seat list (data ids and the replay header's words, not player-facing text).
    private static string SeatsText(GameData data, System.Collections.Immutable.ImmutableArray<PlayerSeat> seats)
    {
        var sb = new System.Text.StringBuilder();
        foreach (PlayerSeat seat in seats)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(seat.Faction >= 0 ? data.Factions[seat.Faction].Key : "-");
            if (seat.Controller == SeatController.Ai) sb.Append(" ai ").Append(DataLimits.AiDifficultyIds[(int)seat.Difficulty]);
            else sb.Append(" human");
        }
        return sb.ToString();
    }

    private static int Halls(StartBasePlan? plan)
    {
        if (plan == null) return 0;
        int n = 0;
        foreach (int anchor in plan.HallAnchor) if (anchor >= 0) n++;
        return n;
    }

    public override void _ExitTree()
    {
        // Lets the headless smoke log show the sim actually ticked.
        if (_runner.Simulation != null)
            GD.Print($"Match stopped at tick {_runner.Simulation.TickNumber}");
    }
}
