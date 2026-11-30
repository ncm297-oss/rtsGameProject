using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V36's pictures (criterion 11; definition of done 3): windowed, <c>&amp; $env:GODOT --path game
/// res://tests/RamLogShots.tscn -- --shots &lt;dir&gt;</c>. Not in the scene loop (its name does not end in Test).
/// </summary>
/// <remarks>
/// Saves <c>m6v36-ram-swing-strip-20m.png</c> (a Ram battering a building to its west, seen from the side: six crops through one
/// swing, at rest, mid-windup, at the hit, and three of the way back), <c>m6v36-ram-hit-20m.png</c> (the whole frame at the hit),
/// <c>m6v36-ram-ramp-*</c> (a Ram on a ramp's middle at rest and with its log posed at its foremost by hand: the view draws the
/// same pose relative to the tilted model, <c>RamLogTest</c> (9)), <c>m6v36-ram-wrecks-*</c> (a dead Ram of each player beside
/// a dead Catapult and a live Ram) and <c>m6v36-rush-*</c> (three Catapults rushed by twenty swordsmen: a Catapult whose windup
/// ran out with no shot, its arm easing back and then down with its stone in the bucket).
/// </remarks>
public partial class RamLogShots : MachineSceneBase
{
    private string _dir = "";
    private int _ram = -1;

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at < 0 || at + 1 >= args.Length || DisplayServer.GetName() == "headless")
        {
            GD.Print("RAM LOG SHOTS: windowed, with -- --shots <dir>");
            SceneExit.Quit(this, 0);
            return;
        }
        _dir = args[at + 1];
        Directory.CreateDirectory(_dir);
        UnitViews.UseModels = true;
        try
        {
            GetTree().Root.Size = new Vector2I(1600, 900);
            await Frames(1);
            LoadData();
            var probe = new UnitModels(Data, new uint[] { 0xC03030 });
            foreach (int t in Rigid) if (_ram < 0 && probe.PartsOf(t)?.Hang != null) _ram = t;
            StartMatch(fog: false);
            // A held unit of the second player far off keeps it standing while its buildings fall.
            int keeper = Spawn(1, _ram, FlatSpot(60, 6));
            Sim.Enqueue(Command.HoldPosition(1, Handle(keeper)));
            await Strip();
            await Ramp();
            await Wrecks();
            await Rush();
            await EndMatch();
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish("RAM LOG SHOTS");
    }

    private async Task Save(string name, NVector2 focus, float zoom)
    {
        Camera.SetZoom(zoom);
        Camera.SetFocus(focus.X, focus.Y);
        Image img = await Shot();
        string path = Path.Combine(_dir, $"{name}-{zoom:0}m.png");
        GD.Print($"screenshot {path} ({img.SavePng(path)})");
    }

    private int SpawnBuilding(int player, NVector2 centre)
    {
        int faction = W.Config.Seats[player].Faction, type = -1;
        for (int b = 0; b < Data.Buildings.Length; b++)
            if (Data.Buildings[b].Faction == faction && Data.Buildings[b].Hp > 0 && Data.Buildings[b].FootprintWidth >= 3 && (type < 0 || Data.Buildings[b].Hp > Data.Buildings[type].Hp)) type = b;
        BuildingDef def = Data.Buildings[type];
        var anchor = centre - new NVector2(def.FootprintWidth, def.FootprintHeight) * (Rts.Sim.Map.MapConstants.CellSize / 2f) + new NVector2(0.5f, 0.5f);
        Sim.Enqueue(Command.SpawnBuilding(player, type, anchor));
        Tick();
        Tick();
        for (int i = 0; i < W.Buildings.Capacity; i++)
            if (W.Buildings.Alive[i] && W.Buildings.Owner[i] == player) return i;
        return -1;
    }

    // ---- the strip ----

    private async Task Strip()
    {
        NVector2 spot = FlatSpot(reach: 10);
        int b = SpawnBuilding(1, spot);
        float east = (W.Buildings.Cell[b] % W.NavGrid.Width + Data.Buildings[W.Buildings.TypeId[b]].FootprintWidth) * Rts.Sim.Map.MapConstants.CellSize;
        int r = Spawn(0, _ram, new NVector2(east + 2.5f, spot.Y));
        Sim.Enqueue(Command.Attack(0, Handle(r), new EntityHandle(b, W.Buildings.Generation[b]), true));
        AttackDef attack = Data.Units[_ram].Attack;
        float span = UnitViews.SwingReturnTicks(attack.WindupTicks, attack.CooldownTicks);
        // Up to the first hit, then the next swing's first tick: the poses are taken through the second swing (the Ram stands).
        int hp = W.Buildings.Hp[b];
        for (int t = 0; t < 400 && W.Buildings.Hp[b] == hp; t++) Tick();
        for (int t = 0; t < 200 && U.WindupTicks[r] != attack.WindupTicks; t++) Tick();
        var poses = new List<(string Label, int TicksFromStart, float Alpha)>
        {
            ("rest", -1, 0f), ("windup", attack.WindupTicks / 2, 0.5f), ("hit", attack.WindupTicks, 0f),
            ("back 1/3", attack.WindupTicks + (int)(span / 3f), 0.5f), ("back 2/3", attack.WindupTicks + (int)(span * 2f / 3f), 0.5f), ("rest again", attack.WindupTicks + (int)span + 2, 0.5f),
        };
        int start = W.TickNumber;
        var crops = new List<Image>();
        const int cw = 300, ch = 240;
        foreach ((string label, int ticks, float alpha) in poses)
        {
            if (ticks < 0)
            {
                // The frame before the windup began: the previous tick's pose at alpha 1 is at rest (back before each windup).
                Units.Sync(W, 0f, 0f);
            }
            else
            {
                while (W.TickNumber < start + ticks) Tick();
                Draw(alpha, 1f / 60f);
            }
            NVector2 p = U.Position[r];
            Camera.SetZoom(20f);
            Camera.SetFocus(p.X - 0.8f, p.Y);
            Image img = await Shot();
            Vector2 c = Camera.UnprojectPosition(new Vector3(p.X - 0.8f, TerrainHeight.At(W.Heightmap, p.X, p.Y) + 0.8f, p.Y));
            var rect = new Rect2I(Math.Clamp((int)c.X - cw / 2, 0, img.GetWidth() - cw), Math.Clamp((int)c.Y - ch / 2, 0, img.GetHeight() - ch), cw, ch);
            crops.Add(img.GetRegion(rect));
            GD.Print($"strip {label}: tick {W.TickNumber}, share {Units.ShownSwing(r):F3}, building hp {W.Buildings.Hp[b]}");
            if (label == "hit")
            {
                string full = Path.Combine(_dir, "m6v36-ram-hit-20m.png");
                GD.Print($"screenshot {full} ({img.SavePng(full)})");
            }
        }
        Image strip = Image.CreateEmpty(cw * crops.Count + 4 * (crops.Count - 1), ch, false, crops[0].GetFormat());
        strip.Fill(Colors.Black);
        for (int k = 0; k < crops.Count; k++) strip.BlitRect(crops[k], new Rect2I(0, 0, cw, ch), new Vector2I(k * (cw + 4), 0));
        string path = Path.Combine(_dir, "m6v36-ram-swing-strip-20m.png");
        GD.Print($"screenshot {path} ({strip.SavePng(path)})");
        Free(r);
    }

    // ---- on a ramp ----

    private async Task Ramp()
    {
        (NVector2 mid, NVector2 up, float half, float width) = Ramps()[0];
        int r = Spawn(0, _ram, mid);
        // Facing across the ramp: the log swings across the slope, the frame tilted under it.
        Place(r, mid, MathF.Atan2(up.X, -up.Y));
        for (int t = 0; t < 3; t++) Tick();
        Draw(1f, 0f);
        await Save("m6v36-ram-ramp-rest", mid, 20f);
        // By hand, for the picture: the log and ropes at their foremost (the view draws exactly this pose relative to the tilted
        // model when the hit lands: RamLogTest (9)).
        UnitModels.Parts parts = Units.Models!.PartsOf(_ram)!;
        Units.HangNodeOf(r)!.Transform = parts.HangPose(1f);
        if (Units.RopesNodeOf(r) is Node3D ropes) ropes.Transform = parts.RopesPose(1f);
        GD.Print($"ramp: tilt {Units.ShownTilt(r)}");
        await Save("m6v36-ram-ramp-foremost", mid, 20f);
        Units.HangNodeOf(r)!.Transform = parts.HangPose(0f);
        if (Units.RopesNodeOf(r) is Node3D back) back.Transform = parts.RopesPose(0f);
        Free(r);
    }

    // ---- wrecks ----

    private async Task Wrecks()
    {
        NVector2 spot = FlatSpot(skip: 40, reach: 9);
        (int Player, int Type, NVector2 At, float Facing)[] dead =
        {
            (0, _ram, spot + new NVector2(-3.5f, -2f), 2.6f), (1, _ram, spot + new NVector2(-3.5f, 2f), 0.4f),
            (0, Swinger, spot + new NVector2(0.5f, -2f), 2.0f),
        };
        foreach ((int p, int type, NVector2 at, float facing) in dead)
        {
            int s = Spawn(p, type, at);
            Place(s, at, facing);
            EntityHandle h = Handle(s);
            U.Free(h);
            Combat.AddDeaths(W, new[] { new DeathEvent(h, false, type, p, 1 - p, at) }, W.TickNumber);
        }
        int live = Spawn(0, _ram, spot + new NVector2(1f, 2.5f));
        Place(live, spot + new NVector2(1f, 2.5f), 0.4f);
        Tick();
        Draw(1f, 0f);
        GD.Print($"wrecks: {Combat.WrecksShown} drawn");
        await Save("m6v36-ram-wrecks", spot, 20f);
        await Save("m6v36-ram-wrecks", spot, 40f);
        Free(live);
    }

    // ---- the rush ----

    private async Task Rush()
    {
        NVector2 spot = FlatSpot(skip: 80, reach: 14);
        int sword = -1;
        int faction = W.Config.Seats[1].Faction;
        for (int t = 0; t < Data.Units.Length; t++)
        {
            UnitDef u = Data.Units[t];
            if (u.Faction != faction || u.IsWorker || Array.IndexOf(Rigid, t) >= 0 || u.SpeedPerTick <= 0 || u.Attack.Value <= 0 || u.Attack.ProjectileTypeId >= 0 || u.Attack.Targets == AttackTargets.Buildings) continue;
            if (sword < 0 || u.Hp > Data.Units[sword].Hp) sword = t;
        }
        var cats = new List<int>();
        var swords = new List<int>();
        for (int k = 0; k < 3; k++) Sim.Enqueue(Command.SpawnUnit(0, Swinger, spot + new NVector2(0f, (k - 1) * 4f)));
        for (int k = 0; k < 20; k++) Sim.Enqueue(Command.SpawnUnit(1, sword, spot + new NVector2(-8.4f - (k / 4) * 5.5f, ((k % 4) - 1.5f) * 2.5f)));
        Tick();
        Tick();
        for (int i = 0; i < U.Capacity; i++)
        {
            if (!U.Alive[i]) continue;
            if (U.TypeId[i] == Swinger && U.Owner[i] == 0 && NVector2.Distance(U.Position[i], spot) < 6f) cats.Add(i);
            else if (U.TypeId[i] == sword && U.Owner[i] == 1 && NVector2.Distance(U.Position[i], spot) < 40f) swords.Add(i);
        }
        for (int k = 0; k < cats.Count && k < swords.Count; k++) Sim.Enqueue(Command.Attack(0, Handle(cats[k]), Handle(swords[k]), false));
        foreach (int s in swords) Sim.Enqueue(Command.AttackMove(1, Handle(s), spot));
        AttackDef attack = Data.Units[Swinger].Attack;
        int easing = -1, down = -1;
        for (int t = 0; t < 400 && down < 0; t++)
        {
            Tick();
            Draw(0.5f, 0f);
            foreach (int c in cats)
            {
                if (!U.Alive[c] || Units.NoteOf(W, c) != UnitViews.SwingNote.NoShot) continue;
                int since = attack.CooldownTicks - attack.WindupTicks - U.CooldownTicks[c];
                if (easing < 0 && since == 2)
                {
                    easing = c;
                    GD.Print($"rush: Catapult {c} easing back from a windup with no shot: arm {Units.ShownSwingDegrees(c):F1} deg, stone hidden {Units.ShotHidden(c)}");
                    await Save("m6v36-rush-easing", U.Position[c], 20f);
                }
                if (since == 12)
                {
                    down = c;
                    GD.Print($"rush: Catapult {c} 12 ticks after a windup with no shot: arm {Units.ShownSwingDegrees(c):F1} deg, stone hidden {Units.ShotHidden(c)}");
                    await Save("m6v36-rush-arm-down", U.Position[c], 20f);
                    await Save("m6v36-rush-arm-down", U.Position[c], 40f);
                }
            }
        }
    }
}
