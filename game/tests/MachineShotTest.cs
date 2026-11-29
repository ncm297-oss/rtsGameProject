using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V35 criterion 5: the Catapult's stone (the rigid model type whose file has a swing and a shot; no unit id literal) is drawn
/// leaving its bucket, and the stone lying in the bucket is hidden while its shot is near.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/MachineShotTest.tscn</c>; prints
/// "MACHINE SHOT TEST PASS" or FAIL lines. Each release is real combat: the Catapult attacks a held enemy dummy (kept alive) 10 m
/// along its facing, and the frame of its release tick (the tick its shot is fired, alpha 0) is drawn by the real views. The gap
/// is the shot's first drawn point (<see cref="ProjectileViews.DrawnAt"/>) to the bucket's drawn centre (the arm mesh's vertices
/// on the atlas's <c>bucket</c> tile, through the arm node as drawn). Rows, each checked under 0.15 m:
/// <list type="bullet">
/// <item>(F) flat ground, four facings.</item>
/// <item>(S) every ramp of the seed-1 map, at its middle and a metre in from its foot and its top, four facings (up, down,
/// across, 45 degrees).</item>
/// <item>(Y) 2,000 seeded random placements (seed 3535) over every ramp's cells grown by 4 m (passable cells), uniform facings:
/// each once at rest, and once driven in over the windup (the ground point moving every tick until the release, so the tilt
/// is still easing toward the rule's plane when the stone leaves: the share caught easing is printed). A placement with no
/// shot (its dummy past the map's edge or a wall) is drawn again and counted.</item>
/// <item>(H) on every one of those, every frame (three a tick) from the release tick until the shot is 1 m from the bucket: the
/// stone in the bucket is not visible.</item>
/// </list>
/// A player-0 spotter stands beside the dummy (the other rigid type, which takes buildings only), so the dummy is seen
/// whatever lies between. A placement where no shot came within 40 ticks is counted and skipped; at most a tenth may be.
/// </remarks>
public partial class MachineShotTest : MachineSceneBase
{
    private const string Tag = "MACHINE SHOT TEST";
    private const float Bound = 0.15f;
    private int _c = -1, _d = -1, _spotter = -1;
    private Vector3 _bucket;
    private int _stoneSeen;
    private string _stoneSeenAt = "";

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            if (Check(Swinger >= 0, "no rigidModels type has a swing"))
            {
                StartMatch(fog: false);
                NVector2 spot = FlatSpot(reach: 9);
                _c = Spawn(0, Swinger, spot);
                _d = Spawn(1, Still, spot + new NVector2(-10f, 0f));
                Sim.Enqueue(Command.HoldPosition(1, Handle(_d)));
                // A player-0 machine beside the dummy (it takes buildings only, so it never fights): the player sees the dummy
                // whatever lies between it and the Catapult (a cliff hides higher ground from a unit's own eyes).
                _spotter = Spawn(0, Still, spot + new NVector2(-10f, 1.5f));
                Sim.Enqueue(Command.HoldPosition(0, Handle(_spotter)));
                Tick();
                Draw(1f, 0f);
                _bucket = TileCentreInSwing(_c, "bucket");
                GD.Print(string.Create(CultureInfo.InvariantCulture, $"bucket centre in the arm's frame {_bucket}; the stone's place in the model with the arm at the beam {Units.Models!.PartsOf(Swinger)!.ShotInModel(1f)}"));
                if (Check(float.IsFinite(_bucket.X), "no bucket vertices on the arm"))
                {
                    var flat = new List<(NVector2, float)>();
                    for (int k = 0; k < 4; k++) flat.Add((spot, k * MathF.PI / 2f + 0.3f));
                    Row("(F) flat ground", flat, easing: false);
                    var ramps = new List<(NVector2, float)>();
                    foreach ((NVector2 mid, NVector2 up, float half, float width) in Ramps())
                    {
                        float axis = MathF.Atan2(up.Y, up.X);
                        foreach (NVector2 at in new[] { mid, mid + up * (half - 1f), mid - up * (half - 1f) })
                            foreach (float facing in new[] { axis, axis + MathF.PI, axis + MathF.PI / 2f, axis + MathF.PI / 4f })
                                ramps.Add((at, facing));
                    }
                    Row("(S) every ramp, middle, foot and top, four facings", ramps, easing: false);
                    RandomRow(2000, 3535);
                    GD.Print($"(H) frames from a release until its shot is 1 m from the bucket with the stone in the bucket visible: {_stoneSeen}{_stoneSeenAt}");
                    Check(_stoneSeen == 0, $"(H) {_stoneSeen} frames show the stone in the bucket while its shot is within 1 m{_stoneSeenAt}");
                }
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

    // (Y): seeded placements until `count` gave a shot both at rest and driven in (a placement whose dummy the Catapult
    // could not shoot at, past the map's edge or a wall, is drawn again and counted).
    private void RandomRow(int count, int seed)
    {
        List<(NVector2 At, float Facing)> candidates = RandomPlacements(count * 2, seed);
        float worstRest = 0f, worstEased = 0f;
        string restAt = "", easedAt = "";
        int done = 0, redrawn = 0, eased = 0;
        double sum = 0;
        foreach ((NVector2 at, float facing) in candidates)
        {
            if (done == count) break;
            float rest = Release(at, facing, false, out _);
            bool wasEasing = false;
            float moving = float.IsNaN(rest) ? float.NaN : Release(at, facing, true, out wasEasing);
            if (float.IsNaN(moving)) { redrawn++; continue; }
            done++;
            if (wasEasing) eased++;
            sum += rest + moving;
            string where = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing):F0}");
            if (rest > worstRest) { worstRest = rest; restAt = where; }
            if (moving > worstEased) { worstEased = moving; easedAt = where; }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"(Y) {done} seeded random placements on and beside the ramps ({redrawn} drawn again: no shot), each released at rest and driven in ({eased} of those with the tilt still easing): the shot's first drawn point at most {worstRest:F3} m from the bucket's drawn centre at rest at {restAt}, at most {worstEased:F3} m driven in at {easedAt}, {sum / Math.Max(1, 2 * done):F3} m on average"));
        Check(done == count && worstRest <= Bound && worstEased <= Bound && eased > 0, $"(Y) {done} of {count} placements, worst {worstRest} m at rest, {worstEased} m driven in, {eased} easing");
    }

    private List<(NVector2, float)> RandomPlacements(int count, int seed)
    {
        var boxes = new List<(float X0, float Y0, float X1, float Y1)>();
        foreach ((NVector2 mid, NVector2 up, float half, float width) in Ramps())
        {
            NVector2 across = new(-up.Y, up.X);
            NVector2 a = mid + up * half + across * (width / 2f), b = mid - up * half - across * (width / 2f);
            boxes.Add((MathF.Min(a.X, b.X) - 4f, MathF.Min(a.Y, b.Y) - 4f, MathF.Max(a.X, b.X) + 4f, MathF.Max(a.Y, b.Y) + 4f));
        }
        var rng = new Random(seed);
        var list = new List<(NVector2, float)>();
        while (list.Count < count)
        {
            var box = boxes[rng.Next(boxes.Count)];
            var at = new NVector2(box.X0 + (float)rng.NextDouble() * (box.X1 - box.X0), box.Y0 + (float)rng.NextDouble() * (box.Y1 - box.Y0));
            float facing = (float)(rng.NextDouble() * Math.Tau);
            if (!W.NavGrid.WorldToCell(at, out int x, out int y) || !W.NavGrid.IsPassable(x, y)) continue;
            list.Add((at, facing));
        }
        return list;
    }

    private void Row(string label, List<(NVector2 At, float Facing)> placements, bool easing)
    {
        float worst = 0f;
        string worstAt = "";
        int measured = 0, skipped = 0, eased = 0;
        double sum = 0;
        foreach ((NVector2 at, float facing) in placements)
        {
            float gap = Release(at, facing, easing, out bool wasEasing);
            if (float.IsNaN(gap)) { skipped++; continue; }
            measured++;
            sum += gap;
            if (wasEasing) eased++;
            if (gap > worst) { worst = gap; worstAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing):F0}"); }
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"{label}: {measured} releases ({skipped} skipped, no shot in 40 ticks){(easing ? $", {eased} of them with the tilt still easing" : "")}: the shot's first drawn point at most {worst:F3} m from the bucket's drawn centre at {worstAt}, {sum / Math.Max(1, measured):F3} m on average"));
        Check(measured > 0 && skipped * 10 <= placements.Count && worst <= Bound, $"{label}: {measured} measured, {skipped} skipped, worst {worst} m at {worstAt}");
    }

    // One release of the Catapult at `at` facing `facing` (driven in over the windup when `easing`); returns the gap from its
    // shot's first drawn point to the bucket's drawn centre, NaN when no shot came.
    private float Release(NVector2 at, float facing, bool easing, out bool wasEasing)
    {
        wasEasing = false;
        var dir = new NVector2(MathF.Cos(facing), MathF.Sin(facing));
        EntityHandle c = Handle(_c);
        Place(_c, easing ? at - dir * 2f : at, facing);
        Place(_d, at + dir * 10f, facing + MathF.PI);
        U.CooldownTicks[_c] = 0;
        U.WindupTicks[_c] = 0;
        U.Hp[_d] = W.MaxHp(_d);
        // The spotter beside the dummy, then a fog update so the player sees it before the order.
        NVector2 side = new(-dir.Y, dir.X);
        for (int t = 0; t < 5; t++)
        {
            Place(_c, easing ? at - dir * 2f : at, facing);
            Place(_d, at + dir * 10f, facing + MathF.PI);
            Place(_spotter, at + dir * 10f + side * 1.5f, facing);
            Tick();
        }
        Units.Sync(W, 1f, 0f); // a fresh start: the tilt on the rule's plane
        Sim.Enqueue(Command.Attack(0, c, Handle(_d), false));
        int windup = Data.Units[Swinger].Attack.WindupTicks;
        for (int t = 0; t < 40; t++)
        {
            if (easing)
            {
                // Driven in: a step a tick toward `at`, arriving on the release tick (the windup's last), so the tilt is still
                // easing when the stone leaves.
                int left = U.WindupTicks[_c] > 0 ? U.WindupTicks[_c] - 1 : windup;
                NVector2 now = at - dir * (2f * left / windup);
                U.PrevPosition[_c] = U.Position[_c];
                U.Position[_c] = now;
            }
            else Place(_c, at, U.Facing[_c]);
            Place(_d, at + dir * 10f, U.Facing[_d]);
            Place(_spotter, at + dir * 10f + side * 1.5f, facing);
            Tick();
            U.Hp[_d] = W.MaxHp(_d);
            int shot = NewShot(c);
            for (int f = 0; f < 3; f++)
            {
                float alpha = f / 3f;
                Units.Sync(W, alpha, 1f / 60f);
                Shots.Sync(W, alpha);
                if (shot < 0) continue;
                float gap = float.NaN;
                Vector3 bucket = Units.SwingNodeOf(_c)!.GlobalTransform * _bucket;
                for (int k = 0; k < Shots.Shown; k++)
                {
                    if (Shots.DrawnSlot(k) != shot) continue;
                    if (f == 0) gap = Shots.DrawnAt(k).DistanceTo(bucket);
                }
                if (f == 0)
                {
                    var yaw = new Basis(Vector3.Up, UnitViews.Yaw(U.Facing[_c]));
                    wasEasing = Units.ShownTilt(_c) != Units.RulePlane(W.Heightmap, UnitViews.GroundPoint(W, _c, 0f), yaw, Swinger);
                    StoneRows(c, shot);
                    return gap;
                }
            }
        }
        return float.NaN;
    }

    // (H): from the release frame on, while its shot is within 1 m of the bucket, the stone in the bucket is not shown.
    private void StoneRows(EntityHandle c, int shot)
    {
        for (int t = 0; t < 6; t++)
        {
            for (int f = 0; f < 3; f++)
            {
                float alpha = f / 3f;
                Units.Sync(W, alpha, 1f / 60f);
                Shots.Sync(W, alpha);
                Vector3 bucket = Units.SwingNodeOf(_c)!.GlobalTransform * _bucket;
                for (int k = 0; k < Shots.Shown; k++)
                {
                    if (Shots.DrawnSlot(k) != shot || Shots.DrawnAt(k).DistanceTo(bucket) > 1f) continue;
                    bool visible = Units.ShotNodeOf(_c) is Node3D stone && stone.IsVisibleInTree();
                    if (!visible) continue;
                    if (_stoneSeen++ == 0) _stoneSeenAt = string.Create(CultureInfo.InvariantCulture, $" (first at tick {W.TickNumber}, alpha {alpha:F2})");
                }
            }
            Tick();
        }
    }

    // The projectile slot `attacker` fired on the last tick (still at its launch point), or -1.
    private int NewShot(EntityHandle attacker)
    {
        ProjectileStore p = W.Projectiles;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && ShotEnds.Of(p, k).Attacker == attacker && p.Position[k] == p.PrevPosition[k]) return k;
        return -1;
    }
}
