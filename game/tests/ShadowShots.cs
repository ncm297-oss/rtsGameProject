using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M8-V1 item F: the owner's pictures of the screen the day the Shadow lands, taken on a tree whose data carries the Shadow
/// faction (the rehearsal copy laid over <c>game/data</c>, or the roster once it is on main): the skirmish setup's faction list,
/// a Shadow base, hidden own Archers at a forest edge beside a seen unit, the Kennels' card with the Hound's count, and the
/// Sorcerer's card before Wraith-binding. Windowed only, not in the scene loop (no "Test" in its name):
/// <c>&amp; $env:GODOT --path game res://tests/ShadowShots.tscn -- --shots &lt;dir&gt;</c>. Prints "SHADOW SHOTS PASS".
/// </summary>
public partial class ShadowShots : Node
{
    private const string Tag = "SHADOW SHOTS";
    private readonly List<string> _failures = new();
    private string _shots = "";
    private GameData _data = null!;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at >= 0 && at + 1 < args.Length) _shots = args[at + 1];
        try
        {
            if (_shots.Length == 0 || DisplayServer.GetName() == "headless") throw new InvalidOperationException("windowed with -- --shots <dir> only");
            GetTree().Root.Size = new Vector2I(1152, 648);
            await Frames(2);
            DataLoadResult loaded = DataLoader.LoadAll(ProjectSettings.GlobalizePath("res://data"));
            if (!loaded.Ok) throw new InvalidOperationException("data failed to load: " + string.Join("; ", loaded.Errors));
            _data = loaded.Data!;
            if (_data.FindUnit("shadow_hound") < 0) throw new InvalidOperationException("no Shadow faction in this tree's data");
            await SetupPicture();
            await MatchPictures();
        }
        catch (Exception ex)
        {
            _failures.Add($"exception: {ex.Message}");
        }
        foreach (string f in _failures) GD.Print($"{Tag} FAIL: {f}");
        if (_failures.Count == 0) GD.Print($"{Tag} PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    // 1: the skirmish setup, the first slot's faction list open (four factions).
    private async Task SetupPicture()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
        main.UserArgs = new[] { Main.NoConfineFlag };
        main.SettingsPath = $"user://shadow-shots-{OS.GetProcessId()}/settings.cfg";
        AddChild(main);
        await Frames(2);
        main.ShowSetup();
        await Frames(2);
        SkirmishSetup setup = main.Setup!;
        for (int k = 0; k < SkirmishSetup.MaxSlots; k++) setup.AddSlot();
        await Frames(2);
        OptionButton factions = setup.FactionOptions[0];
        GD.Print($"setup: {factions.ItemCount} factions in the list");
        Check(factions.ItemCount == 4, $"the faction list has {factions.ItemCount} items");
        factions.ShowPopup();
        await Save("m8v1-rehearsal-setup-four-factions");
        factions.GetPopup().Hide();
        RemoveChild(main);
        main.QueueFree();
        await Frames(2);
    }

    // 2-5: a match with the local player Shadow.
    private async Task MatchPictures()
    {
        var match = GD.Load<PackedScene>("res://scenes/Match.tscn").Instantiate<Match>();
        AddChild(match);
        match.Start(_data, LaunchOptions.Parse(new[] { "--seed", "1", "--units", "0", "--mute", "--resources", "high", "--faction", "1", "shadow" }));
        var runner = match.GetNode<SimRunner>("SimRunner");
        runner.ProcessMode = ProcessModeEnum.Disabled;
        Simulation sim = runner.Simulation!;
        World w = sim.World;
        var camera = match.GetNode<RtsCamera>("RtsCamera");
        camera.EdgePanEnabled = false;
        var sel = match.GetNode<SelectionController>("SelectionController");
        var card = match.GetNode<CommandCard>("Hud/CommandCard");
        void Tick(int n) { for (int i = 0; i < n; i++) { sim.Tick(); match.GetNode<UnitViews>("World3D/UnitViews").NoteHiddenLooks(w); } }
        Tick(2);
        int hall = -1;
        for (int k = 0; k < w.Buildings.Capacity && hall < 0; k++)
            if (w.Buildings.Alive[k] && w.Buildings.Owner[k] == 0 && _data.Buildings[w.Buildings.TypeId[k]].Slot == BuildingSlot.TownHall) hall = k;
        Check(hall >= 0 && _data.Factions[w.FactionOf(0)].Key == "shadow", $"hall {hall}, faction {_data.Factions[w.FactionOf(0)].Key}");
        NVector2 home = SelectionController.SiteCenter(w, hall);
        // Every other Shadow building around the hall (the dev spawn: finished), and one of each Shadow unit in front.
        int faction = w.FactionOf(0), placed = 0;
        var spots = new List<int>();
        for (int b = 0; b < _data.Buildings.Length; b++)
        {
            if (_data.Buildings[b].Faction != faction || _data.Buildings[b].Slot == BuildingSlot.TownHall) continue;
            int cell = FreeAnchor(w, b, home, spots);
            if (cell < 0) continue;
            spots.Add(cell);
            sim.Enqueue(Command.SpawnBuilding(0, b, PlacementGhost.AnchorPoint(w.NavGrid, cell)));
            placed++;
        }
        Tick(2);
        int k2 = 0;
        foreach (UnitDef u in _data.Units)
            if (u.Faction == faction && !u.IsSummonedSlot) sim.Enqueue(Command.SpawnUnit(0, u.Id, home + new NVector2(-6f + 2f * k2++, 9f)));
        Tick(4);
        camera.SetZoom(40f);
        camera.SetFocus(home.X, home.Y + 4f);
        await Save("m8v1-rehearsal-shadow-base");

        // 3: own Archers beside a forest, hidden after the delay, beside a seen unit (a Ram walking in the open).
        int archer = _data.FindUnit("shadow_archer"), ram = _data.FindUnit("shadow_edur_ram");
        NVector2 edge = ForestEdge(w, home, out NVector2 outward);
        for (int k = 0; k < 5; k++) sim.Enqueue(Command.SpawnUnit(0, archer, edge + outward * 1.2f + Perp(outward) * (k - 2) * 1.4f));
        sim.Enqueue(Command.SpawnUnit(0, ram, edge + outward * 6f));
        Tick(2);
        int ramSlot = -1;
        for (int i = 0; i < w.Units.Capacity; i++) if (w.Units.Alive[i] && w.Units.TypeId[i] == ram && NVector2.Distance(w.Units.Position[i], edge) < 9f) ramSlot = i;
        Tick(80);
        if (ramSlot >= 0) sim.Enqueue(Command.Move(0, new EntityHandle(ramSlot, w.Units.Generation[ramSlot]), edge + outward * 6f + Perp(outward) * 6f));
        Tick(8);
        int hidden = 0;
        for (int i = 0; i < w.Units.Capacity; i++) if (w.Units.Alive[i] && w.Units.TypeId[i] == archer && w.IsStealthed(i)) hidden++;
        GD.Print($"forest edge: {hidden} Archers hidden, the Ram Stealthed {ramSlot >= 0 && w.IsStealthed(ramSlot)}");
        Check(hidden >= 5, $"{hidden} Archers hidden at the forest edge");
        camera.SetZoom(26f);
        camera.SetFocus(edge.X + outward.X * 3f, edge.Y + outward.Y * 3f);
        await Save("m8v1-rehearsal-hidden-archers");

        // 4: the Kennels' card with three Hounds alive and one queued.
        int hound = _data.FindUnit("shadow_hound"), kennels = _data.FindBuilding("shadow_kennels"), kennelSlot = -1;
        for (int k = 0; k < w.Buildings.Capacity; k++) if (w.Buildings.Alive[k] && w.Buildings.TypeId[k] == kennels) kennelSlot = k;
        for (int k = 0; k < 3; k++) sim.Enqueue(Command.SpawnUnit(0, hound, home + new NVector2(4f + 2f * k, -9f)));
        if (kennelSlot >= 0) sim.Enqueue(Command.Train(0, SelectionController.SiteCenter(w, kennelSlot), hound));
        Tick(3);
        Check(kennelSlot >= 0 && sel.SelectBuilding(kennelSlot), "no Kennels to select");
        card.Sync();
        camera.SetZoom(40f);
        camera.SetFocus(home.X, home.Y);
        await Save("m8v1-rehearsal-hound-count");

        // 5: the Sorcerer's card before Wraith-binding: Shadow-step live, Summon Wraiths greyed.
        int sorcerer = _data.FindUnit("shadow_krisnan_sorcerer"), sorcSlot = -1;
        for (int i = 0; i < w.Units.Capacity; i++) if (w.Units.Alive[i] && w.Units.TypeId[i] == sorcerer) sorcSlot = i;
        sel.ClearBuilding();
        sel.Selection.Clear();
        if (sorcSlot >= 0) sel.Selection.Add(new EntityHandle(sorcSlot, w.Units.Generation[sorcSlot]));
        sel.Subgroups.Update(sel.Selection.Items, w.Units.TypeId, reset: true);
        card.Sync();
        int greyed = 0, live = 0;
        for (int i = 0; i < CommandCard.Cells; i++)
        {
            if (card.AbilityAt(i) < 0) continue;
            if (card.AbilitySecondsAt(i) == CommandCard.LockedAbility) greyed++;
            else live++;
        }
        GD.Print($"sorcerer's card: {live} live spells, {greyed} locked");
        Check(sorcSlot >= 0 && greyed == 1 && live == 1, $"the Sorcerer's card: {live} live, {greyed} locked");
        await Save("m8v1-rehearsal-sorcerer-spells");
        RemoveChild(match);
        match.QueueFree();
        await Frames(2);
    }

    private static NVector2 Perp(NVector2 v) => new(-v.Y, v.X);

    // A standing tree with open ground on one side, nearest `near`: the open cell beside it and the way out of the wood.
    private NVector2 ForestEdge(World w, NVector2 near, out NVector2 outward)
    {
        NavGrid g = w.NavGrid;
        float best = float.MaxValue;
        NVector2 found = near;
        outward = new NVector2(1f, 0f);
        ResourceStore r = w.Resources;
        for (int k = 0; k < r.Capacity; k++)
        {
            if (!r.Alive[k] || _data.Resources[r.TypeId[k]].Resource != ResourceKind.Wood) continue;
            int cx = r.Cell[k] % g.Width, cy = r.Cell[k] / g.Width;
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                bool open = true;
                for (int s = 1; s <= 5 && open; s++)
                    for (int side = -2; side <= 2 && open; side++)
                    {
                        int x = cx + dx * s + dy * side, y = cy + dy * s + dx * side;
                        open = g.IsPassable(x, y) && w.Heightmap.LevelAt(x, y) == w.Heightmap.LevelAt(cx + dx, cy + dy);
                    }
                if (!open) continue;
                NVector2 c = g.CellCenter(cx + dx, cy + dy);
                float d = NVector2.Distance(c, near);
                if (d < 25f || d >= best) continue;
                (best, found, outward) = (d, c, new NVector2(dx, dy));
            }
        }
        return found;
    }

    private static int FreeAnchor(World w, int type, NVector2 near, List<int> taken)
    {
        BuildingDef def = w.Data.Buildings[type];
        int best = -1;
        float bestD = float.MaxValue;
        for (int cell = 0; cell < w.NavGrid.Width * w.NavGrid.Height; cell++)
        {
            NVector2 c = StartBase.FootprintCenter(w.NavGrid, def, cell);
            float d = NVector2.Distance(c, near);
            if (d < 10f || d > 30f || d >= bestD) continue;
            if (!w.CanPlace(0, type, cell, out Rts.Sim.Economy.PlacementError e) && e != Rts.Sim.Economy.PlacementError.Requires && e != Rts.Sim.Economy.PlacementError.CannotAfford) continue;
            bool clear = true;
            foreach (int t in taken)
                if (Math.Abs(t % w.NavGrid.Width - cell % w.NavGrid.Width) < def.FootprintWidth + 4 && Math.Abs(t / w.NavGrid.Width - cell / w.NavGrid.Width) < def.FootprintHeight + 4) clear = false;
            if (clear) (best, bestD) = (cell, d);
        }
        return best;
    }

    private async Task Save(string name)
    {
        await Frames(4);
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = Path.Combine(_shots, name + ".png");
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"screenshot {path}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool ok, string message)
    {
        if (!ok) _failures.Add(message);
    }
}
