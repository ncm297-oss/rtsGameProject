using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V35's pictures (criterion 11; definition of done 3): windowed, <c>&amp; $env:GODOT --path game
/// res://tests/MachineMotionShots.tscn -- --shots &lt;dir&gt;</c>. Not in the scene loop (its name does not end in Test).
/// </summary>
/// <remarks>
/// Saves, at zoom 20 and 40 (the match's normal zoom), two Catapults side by side in players 1 and 2's colours throwing west at
/// a dummy each (their swings in step): <c>m6v35-rest-*</c> (the arm at rest), <c>-windup-*</c> (halfway through the windup),
/// <c>-release-*</c> (a frame after the release, the stone just out of the bucket), <c>-return-*</c> (the arm coming back);
/// <c>m6v35-ramp-*</c> (one throwing up a ramp, mid-windup and at the release); <c>m6v35-wrecks-*</c> (a dead Catapult and a
/// dead Ram of each player beside a soldier's corpse disc); <c>m6v35-wreck-fog-*</c> (a fog match: a wreck seen die, then
/// left in explored fog, beside a live enemy Catapult in sight).
/// </remarks>
public partial class MachineMotionShots : MachineSceneBase
{
    private string _dir = "";

    public override async void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = Array.IndexOf(args, "--shots");
        if (at < 0 || at + 1 >= args.Length || DisplayServer.GetName() == "headless")
        {
            GD.Print("MACHINE MOTION SHOTS: windowed, with -- --shots <dir>");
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
            StartMatch(fog: false);
            await Swings();
            await RampSwing();
            await Wrecks();
            await EndMatch();
            StartMatch(fog: true);
            await FogWreck();
            await EndMatch();
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish("MACHINE MOTION SHOTS");
    }

    private async Task Save(string name, NVector2 focus)
    {
        foreach (float zoom in new[] { 20f, 40f })
        {
            Camera.SetZoom(zoom);
            Camera.SetFocus(focus.X, focus.Y);
            Image img = await Shot();
            string path = Path.Combine(_dir, $"{name}-{zoom:0}m.png");
            GD.Print($"screenshot {path} ({img.SavePng(path)})");
        }
    }

    // Two dummies held in place and kept alive (pictures only: hp written back every tick).
    private readonly List<int> _dummies = new();

    private void TickKeep()
    {
        Tick();
        foreach (int d in _dummies)
            if (U.Alive[d]) U.Hp[d] = W.MaxHp(d);
    }

    private int Dummy(int player, NVector2 at)
    {
        int d = Spawn(player, Still, at);
        Sim.Enqueue(Command.HoldPosition(player, Handle(d)));
        _dummies.Add(d);
        return d;
    }

    private async Task Swings()
    {
        NVector2 spot = FlatSpot(reach: 9);
        int a = Spawn(0, Swinger, spot + new NVector2(0f, -1.6f));
        int b = Spawn(1, Swinger, spot + new NVector2(0f, 1.6f));
        int da = Dummy(1, spot + new NVector2(-12f, -1.6f));
        int db = Dummy(0, spot + new NVector2(-12f, 1.6f));
        Place(a, spot + new NVector2(0f, -1.6f), MathF.PI);
        Place(b, spot + new NVector2(0f, 1.6f), MathF.PI);
        TickKeep();
        Draw(1f, 0f);
        await Save("m6v35-rest", spot);
        Sim.Enqueue(Command.Attack(0, Handle(a), Handle(da), false));
        Sim.Enqueue(Command.Attack(1, Handle(b), Handle(db), false));
        int windup = Data.Units[Swinger].Attack.WindupTicks;
        for (int t = 0; t < 200 && U.WindupTicks[a] != windup / 2; t++) TickKeep();
        Draw(0.5f, 1f / 60f);
        GD.Print($"windup: arm {Units.ShownSwingDegrees(a):F1} deg");
        await Save("m6v35-windup", spot);
        for (int t = 0; t < 50 && U.WindupTicks[a] != 0; t++) TickKeep();
        TickKeep();
        Draw(0.35f, 1f / 60f);
        GD.Print($"release: arm {Units.ShownSwingDegrees(a):F1} deg, stone hidden {Units.ShotHidden(a)}, {Shots.ShownLobs} stones in the air");
        await Save("m6v35-release", spot);
        for (int t = 0; t < 30; t++) TickKeep();
        Draw(0.5f, 1f / 60f);
        GD.Print($"return: arm {Units.ShownSwingDegrees(a):F1} deg");
        await Save("m6v35-return", spot);
        foreach (int s in new[] { a, b, da, db }) Free(s);
        _dummies.Clear();
        for (int t = 0; t < 60; t++) TickKeep();
        Draw(1f, 0f);
    }

    private async Task RampSwing()
    {
        (NVector2 mid, NVector2 up, float half, float width) = Ramps()[0];
        float facing = MathF.Atan2(up.Y, up.X);
        int c = Spawn(0, Swinger, mid);
        int d = Dummy(1, mid + up * (half + 8f));
        // A player-0 machine beside the dummy (it takes buildings only): the player sees the dummy up the ramp.
        int spotter = Spawn(0, Still, mid + up * (half + 8f) + new NVector2(-up.Y, up.X) * 2f);
        Sim.Enqueue(Command.HoldPosition(0, Handle(spotter)));
        for (int t = 0; t < 5; t++) TickKeep();
        Place(c, mid, facing);
        Sim.Enqueue(Command.Attack(0, Handle(c), Handle(d), false));
        int windup = Data.Units[Swinger].Attack.WindupTicks;
        for (int t = 0; t < 200 && U.WindupTicks[c] != windup / 2; t++) TickKeep();
        Draw(0.5f, 0f);
        GD.Print($"ramp windup: arm {Units.ShownSwingDegrees(c):F1} deg, tilt {Units.ShownTilt(c)}");
        await Save("m6v35-ramp-windup", mid);
        for (int t = 0; t < 50 && U.WindupTicks[c] != 0; t++) TickKeep();
        TickKeep();
        Draw(0.35f, 1f / 60f);
        await Save("m6v35-ramp-release", mid);
        Free(c);
        Free(d);
        Free(spotter);
        _dummies.Clear();
        for (int t = 0; t < 60; t++) TickKeep();
        Draw(1f, 0f);
    }

    // A dead Catapult and Ram of each player and a soldier's corpse, side by side (the deaths given to the views as the sim
    // would raise them; the slots freed first, so each wreck faces as its machine did).
    private async Task Wrecks()
    {
        NVector2 spot = FlatSpot(reach: 9);
        int soldier = -1;
        for (int t = 0; t < Data.Units.Length && soldier < 0; t++) if (Array.IndexOf(Rigid, t) < 0 && Data.Units[t].Faction == 0 && Data.Units[t].Attack.Value > 0) soldier = t;
        (int Player, int Type, NVector2 At, float Facing)[] dead =
        {
            (0, Swinger, spot + new NVector2(-3.5f, -2f), 2.6f), (1, Swinger, spot + new NVector2(-3.5f, 2f), 0.4f),
            (0, Still, spot + new NVector2(0.5f, -2f), 2.0f), (1, Still, spot + new NVector2(0.5f, 2f), -0.6f),
            (0, soldier, spot + new NVector2(4f, 0f), 0f),
        };
        foreach ((int p, int type, NVector2 at, float facing) in dead)
        {
            int s = Spawn(p, type, at);
            Place(s, at, facing);
            EntityHandle h = Handle(s);
            U.Free(h);
            // At once, as the views read a tick's deaths before the slot can be taken again.
            Combat.AddDeaths(W, new[] { new DeathEvent(h, false, type, p, 1 - p, at) }, W.TickNumber);
        }
        Draw(1f, 0f);
        GD.Print($"wrecks: {Combat.WrecksShown} drawn");
        await Save("m6v35-wrecks", spot);
    }

    // Fog: player 1's Catapult dies in player 0's sight and stays as a wreck in explored fog once the watcher walks off;
    // another of player 1's Catapults stands in sight beside it.
    private async Task FogWreck()
    {
        NVector2 spot = FlatSpot();
        int watcher = Spawn(0, Swinger, spot + new NVector2(6f, 0f));
        int dying = Spawn(1, Swinger, spot);
        Place(watcher, spot + new NVector2(6f, 0f), 0f);
        Place(dying, spot, 2.2f);
        for (int t = 0; t < 8; t++) Tick();
        EntityHandle h = Handle(dying);
        U.Free(h);
        Combat.AddDeaths(W, new[] { new DeathEvent(h, false, Swinger, 1, 0, spot) }, W.TickNumber);
        Draw(1f, 0f);
        GD.Print($"fog: wreck {Combat.WrecksShown} drawn while seen");
        await Save("m6v35-wreck-fog-seen", spot);
        // The watcher walks 40 m off: the wreck's ground is explored, not visible.
        Place(watcher, spot + new NVector2(40f, 0f), 0f);
        for (int t = 0; t < 8; t++) Tick();
        Draw(1f, 0f);
        GD.Print($"fog: wreck {Combat.WrecksShown} kept in explored fog");
        await Save("m6v35-wreck-fog-explored", spot);
    }
}
