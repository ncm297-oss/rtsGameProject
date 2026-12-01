using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M8-V1 criterion 2 (BUG-1971): a shot whose victim a teleport carries off keeps its drawn end height and its flash's height,
/// as a shot whose victim dies in flight does. On <see cref="M8TestData.LostShot"/> (the Heavy Infantry at data scale 1.5 with
/// an instant teleport): a Desert Archer of the second player shoots a held Heavy; the tick its arrow is first seen the Heavy
/// casts the teleport on itself 8 m away (row T) or is freed (row D, the dead target). Every tick of the flight: the shot's
/// drawn end height (<see cref="ProjectileViews.ShotToHeight"/>) is the scaled victim's (1.8 m), the drawn height of the arrow
/// moves in the frame of the carry by no more than it moves between any two other ticks, and its landing mark's flash height is 1.8 m.
/// </summary>
/// <remarks>Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/LostShotViewTest.tscn</c>;
/// prints "LOST SHOT VIEW TEST PASS" or FAIL lines. Red on the base (before the fix: the end height drops to 1.2 m in the frame
/// of the carry and the flash sits at 1.2 m).</remarks>
public partial class LostShotViewTest : MachineSceneBase
{
    private const string Tag = "LOST SHOT VIEW TEST";

    public override async void _Ready()
    {
        try
        {
            await Frames(1);
            Data = M8TestData.LostShot();
            StartMatch(fog: false);
            Row(teleport: true, skip: 0);
            Row(teleport: false, skip: 40);
            await EndMatch();
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish(Tag);
    }

    private void Row(bool teleport, int skip)
    {
        string label = teleport ? "(T) carried off by a teleport" : "(D) died in flight";
        int heavyType = Data.FindUnit(M8TestData.ScaledUnit), archerType = Data.FindUnit("whirlwind_desert_archer");
        float want = ProjectileViews.HeightFor(M8TestData.Scale);
        NVector2 spot = FlatSpot(skip, 12);
        int heavy = Spawn(0, heavyType, spot);
        Sim.Enqueue(Command.HoldPosition(0, Handle(heavy)));
        AttackDef attack = Data.Units[archerType].Attack;
        float gap = attack.Range + Data.Units[archerType].Radius + Data.Units[heavyType].Radius - 1f;
        int archer = Spawn(1, archerType, spot + new NVector2(gap, 0f));
        if (!Check(heavy >= 0 && archer >= 0, $"{label}: heavy {heavy}, archer {archer}")) return;
        EntityHandle victim = Handle(heavy), shooter = Handle(archer);
        Sim.Enqueue(Command.HoldPosition(1, shooter));
        Sim.Enqueue(Command.Attack(1, shooter, victim, false));
        int slot = -1, carryTick = -1, landTick = -1;
        NVector2 aim = default, landedAt = default;
        var ticks = new List<(int Tick, float To, float Drawn)>();
        for (int t = 0; t < 400 && landTick < 0; t++)
        {
            Tick();
            Draw(0.5f, 0.05f);
            ProjectileStore p = W.Projectiles;
            if (slot < 0)
            {
                for (int k = 0; k < p.Capacity && slot < 0; k++)
                {
                    ShotEnds e = ShotEnds.Of(p, k);
                    if (e.Live && !e.AttackerIsBuilding && e.Attacker == shooter && e.Victim == victim) slot = k;
                }
                if (slot < 0) continue;
                // The first tick the arrow is seen: carry the victim off (the cast applies on the next tick) or free it.
                if (teleport) Sim.Enqueue(Command.UseAbility(0, victim, 0, spot + new NVector2(-8f, 0f)));
                else Free(heavy);
            }
            ShotEnds ends = ShotEnds.Of(p, slot);
            if (!ends.Live || ends.Attacker != shooter)
            {
                landTick = W.TickNumber;
                landedAt = aim;
                break;
            }
            aim = p.Target[slot];
            if (carryTick < 0 && ends.Victim != victim) carryTick = W.TickNumber;
            ticks.Add((W.TickNumber, Shots.ShotToHeight(slot), DrawnHeight(slot)));
        }
        if (!Check(slot >= 0 && landTick >= 0, $"{label}: shot slot {slot}, landed on tick {landTick}")) return;
        // The landing's mark: added on the landing tick at the shot's last aim point.
        float flash = float.NaN;
        ImpactMarks marks = Shots.Marks;
        for (int m = 0; m < marks.Capacity; m++)
            if (marks.Active[m] && marks.StartTick[m] == landTick && marks.Position[m] == landedAt) flash = Shots.MarkFlashHeight(m);
        float worstTo = 0f, carryStep = 0f, otherStep = 0f;
        for (int k = 0; k < ticks.Count; k++)
        {
            worstTo = Math.Max(worstTo, MathF.Abs(ticks[k].To - want));
            if (k == 0) continue;
            float step = MathF.Abs(ticks[k].Drawn - ticks[k - 1].Drawn);
            if (ticks[k].Tick == carryTick) carryStep = step;
            else otherStep = Math.Max(otherStep, step);
        }
        float moved = NVector2.Distance(U.Alive[heavy] ? U.Position[heavy] : spot, spot);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"{label}: arrow in slot {slot} for {ticks.Count} ticks, victim lost on tick {carryTick} (the Heavy {moved:F1} m from its spot), landed on {landTick}; drawn end height worst {worstTo:F3} m off {want:F2}; the arrow's drawn height moved {carryStep:F3} m in the frame of the carry (at most {otherStep:F3} m between other ticks); the flash at {flash:F3} m"));
        if (teleport) Check(carryTick > 0 && moved > 5f, $"{label}: the teleport never carried the victim (victim lost on {carryTick}, moved {moved:F1} m)");
        Check(worstTo <= 1e-4f, $"{label}: the drawn end height left {want} m by {worstTo:F3} m");
        Check(!teleport || carryStep <= otherStep + 1e-3f, $"{label}: the arrow's drawn height jumped {carryStep:F3} m in the frame of the carry (others {otherStep:F3})");
        Check(MathF.Abs(flash - want) <= 1e-4f, $"{label}: the landing flash at {flash} m, want {want}");
        Free(archer);
        if (U.Alive[heavy]) Free(heavy);
    }

    // The drawn height over the ground of the slot's shot this frame (NaN when not drawn).
    private float DrawnHeight(int slot)
    {
        for (int k = 0; k < Shots.Shown; k++)
        {
            if (Shots.DrawnSlot(k) != slot) continue;
            Vector3 o = Shots.DrawnAt(k) - Shots.DrawnStartGap(k);
            return o.Y - TerrainHeight.At(W.Heightmap, o.X, o.Z);
        }
        return float.NaN;
    }
}
