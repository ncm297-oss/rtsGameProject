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
/// QA for M8-V1 (session 2026-11-30-2120), BUG-1971 beyond the developer's <c>LostShotViewTest</c>: the victim carried off by
/// a teleport and carried back by a second one while the arrow is still in flight (QA focus 5). On
/// <see cref="M8TestData.LostShot"/>: a Desert Archer shoots a held scaled Heavy; the tick its arrow is first seen the Heavy
/// casts the test teleport on itself 8 m away, beside a second own Heavy that, the tick the carry is seen, casts the same
/// teleport back to the first spot (own units within 2 m go with it). Every tick of the flight the shot's drawn end height
/// stays the scaled victim's (1.8 m), the arrow's drawn height never jumps in the frame of either carry by more than between
/// two other ticks, and the landing flash is at 1.8 m.
/// </summary>
/// <remarks>Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/QaM8V1ShotTest.tscn</c>;
/// prints "QA M8V1 SHOT TEST PASS" or FAIL lines.</remarks>
public partial class QaM8V1ShotTest : MachineSceneBase
{
    private const string Tag = "QA M8V1 SHOT TEST";

    public override async void _Ready()
    {
        try
        {
            await Frames(1);
            Data = M8TestData.LostShot();
            StartMatch(fog: false);
            Row();
            await EndMatch();
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish(Tag);
    }

    private void Row()
    {
        const string label = "(B) carried off and back";
        int heavyType = Data.FindUnit(M8TestData.ScaledUnit), archerType = Data.FindUnit("whirlwind_desert_archer");
        float want = ProjectileViews.HeightFor(M8TestData.Scale);
        NVector2 spot = FlatSpot(0, 14);
        NVector2 away = spot + new NVector2(-8f, 0f);
        int heavy = Spawn(0, heavyType, spot);
        int helper = Spawn(0, heavyType, away + new NVector2(0f, 1.3f));
        AttackDef attack = Data.Units[archerType].Attack;
        float gap = attack.Range + Data.Units[archerType].Radius + Data.Units[heavyType].Radius - 1f;
        int archer = Spawn(1, archerType, spot + new NVector2(gap, 0f));
        if (!Check(heavy >= 0 && helper >= 0 && archer >= 0, $"{label}: heavy {heavy}, helper {helper}, archer {archer}")) return;
        EntityHandle victim = Handle(heavy), shooter = Handle(archer), back = Handle(helper);
        Sim.Enqueue(Command.HoldPosition(0, victim));
        Sim.Enqueue(Command.HoldPosition(0, back));
        Sim.Enqueue(Command.HoldPosition(1, shooter));
        Sim.Enqueue(Command.Attack(1, shooter, victim, false));
        int slot = -1, carryTick = -1, backCast = -1, landTick = -1;
        float farthest = 0f;
        NVector2 aim = default, landedAt = default;
        var ticks = new List<(int Tick, float To, float Drawn)>();
        for (int t = 0; t < 400 && landTick < 0; t++)
        {
            Tick();
            Draw(0.5f, 0.05f);
            ProjectileStore p = W.Projectiles;
            if (U.Alive[heavy]) farthest = Math.Max(farthest, NVector2.Distance(U.Position[heavy], spot));
            if (slot < 0)
            {
                for (int k = 0; k < p.Capacity && slot < 0; k++)
                {
                    ShotEnds e = ShotEnds.Of(p, k);
                    if (e.Live && !e.AttackerIsBuilding && e.Attacker == shooter && e.Victim == victim) slot = k;
                }
                if (slot < 0) continue;
                Sim.Enqueue(Command.UseAbility(0, victim, 0, away));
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
            if (carryTick >= 0 && backCast < 0)
            {
                Sim.Enqueue(Command.UseAbility(0, back, 0, spot));
                backCast = W.TickNumber;
            }
            ticks.Add((W.TickNumber, Shots.ShotToHeight(slot), DrawnHeight(slot)));
        }
        if (!Check(slot >= 0 && landTick >= 0, $"{label}: shot slot {slot}, landed on tick {landTick}")) return;
        float flash = float.NaN;
        ImpactMarks marks = Shots.Marks;
        for (int m = 0; m < marks.Capacity; m++)
            if (marks.Active[m] && marks.StartTick[m] == landTick && marks.Position[m] == landedAt) flash = Shots.MarkFlashHeight(m);
        float worstTo = 0f, worstStep = 0f, otherStep = 0f;
        for (int k = 1; k < ticks.Count; k++)
        {
            worstTo = Math.Max(worstTo, MathF.Abs(ticks[k].To - want));
            float step = MathF.Abs(ticks[k].Drawn - ticks[k - 1].Drawn);
            if (ticks[k].Tick >= carryTick && ticks[k].Tick <= backCast + 3) worstStep = Math.Max(worstStep, step);
            else otherStep = Math.Max(otherStep, step);
        }
        if (ticks.Count > 0) worstTo = Math.Max(worstTo, MathF.Abs(ticks[0].To - want));
        float home = U.Alive[heavy] ? NVector2.Distance(U.Position[heavy], spot) : float.NaN;
        string msg = string.Create(CultureInfo.InvariantCulture,
            $"{label}: arrow in slot {slot} for {ticks.Count} ticks, carried on tick {carryTick} (farthest {farthest:F1} m), carried back cast on {backCast}, landed on {landTick}, the Heavy {home:F1} m from its spot at the landing; drawn end height worst {worstTo:F3} m off {want:F2}; the arrow's drawn height moved up to {worstStep:F3} m around the carries ({otherStep:F3} m between other ticks); the flash at {flash:F3} m");
        GD.Print(msg);
        Check(carryTick > 0 && farthest > 5f, $"{label}: the first teleport never carried the victim: {msg}");
        if (!(home < 3f)) GD.Print($"{label}: the second teleport did not bring the victim back before the landing (inconclusive for the return): {msg}");
        Check(worstTo <= 1e-4f, $"{label}: the drawn end height left {want} m: {msg}");
        Check(worstStep <= otherStep + 1e-3f, $"{label}: the arrow's drawn height jumped around a carry: {msg}");
        Check(MathF.Abs(flash - want) <= 1e-4f, $"{label}: the landing flash: {msg}");
        Free(archer);
        if (U.Alive[heavy]) Free(heavy);
        if (U.Alive[helper]) Free(helper);
    }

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
