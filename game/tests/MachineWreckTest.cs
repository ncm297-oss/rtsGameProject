using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Godot;
using Rts.Sim;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.ViewApi;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M6-V35 criterion 7: a dead machine (a rigid model type, the manifest's <c>rigidModels</c>; no unit id literal) leaves its own
/// model as a wreck instead of the corpse disc.
/// </summary>
/// <remarks>
/// Headless, in the scene loop: <c>&amp; $env:GODOT --headless --path game res://tests/MachineWreckTest.tscn</c>; prints "MACHINE
/// WRECK TEST PASS" or FAIL lines. Rows:
/// <list type="bullet">
/// <item>(T) a Catapult and a Ram killed in combat (real deaths: an enemy's blows) each leave one wreck from their death's tick
/// for the corpse marker's time (<see cref="DeathMarkers.UnitLifetimeTicks"/>), gone after, as a soldier's disc beside them.</item>
/// <item>(A) each wreck tipped 15 to 20 degrees off the ground's up, facing as its machine did when it died, the owner's colour
/// on its instance, darker than the live model by <see cref="CombatViews.CorpseShade"/> (its material's brightness against the
/// live team material's 1); the Catapult's wreck draws its body mesh, no vertex of it on the arm's bucket or stone tiles.</item>
/// <item>(R) on ramps: the (S) grid (every ramp, 0.25 m steps from 3 m past its foot to 3 m past its top, five lines across,
/// four facings) checked: no vertex of the wreck more than 0.15 m under the ground (joined to its centre); 2,000 seeded random
/// placements on and beside the ramps measured; a wreck placed through the views is drawn at that transform.</item>
/// <item>(P) 40 machines dying in one tick all leave wrecks (distinct instances); 70 of one type in one tick: the pool's 64 shown,
/// none twice, the rest discs.</item>
/// <item>(C) a soldier's corpse is the disc it was (the transform and colour of M4-V2's rule).</item>
/// <item>(F) fog: a death on ground the player never explored draws nothing (held back, no wreck instance) until it is seen;
/// a wreck seen, then left in explored fog, stays drawn; the wreck material reads the fog texture.</item>
/// <item>(X) with placeholder capsules a machine leaves the disc.</item>
/// </list>
/// </remarks>
public partial class MachineWreckTest : MachineSceneBase
{
    private const string Tag = "MACHINE WRECK TEST";

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Frames(1);
            LoadData();
            if (Check(Swinger >= 0 && Still >= 0, $"want a machine with a swing and one without ({Swinger}, {Still})"))
            {
                StartMatch(fog: false);
                TimeRows();
                SlopeRows();
                PoolRows();
                await EndMatch();
                StartMatch(fog: true);
                FogRows();
                await EndMatch();
                UnitViews.UseModels = false;
                StartMatch(fog: false);
                PlaceholderRow();
                await EndMatch();
                UnitViews.UseModels = true;
            }
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        UnitViews.UseModels = true;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"{Tag}: ran {watch.Elapsed.TotalSeconds:F1} s"));
        Finish(Tag);
    }

    private int Soldier()
    {
        for (int t = 0; t < Data.Units.Length; t++)
            if (Array.IndexOf(Rigid, t) < 0 && Data.Units[t].Faction == W.Config.Seats[1].Faction && Data.Units[t].Attack.Value > 0 && Data.Units[t].Attack.ProjectileTypeId < 0) return t;
        return -1;
    }

    // The marker slot showing the death of `victim` (its position), or -1.
    private int MarkerAt(NVector2 p)
    {
        DeathMarkers m = Combat.Markers;
        int found = -1;
        for (int i = 0; i < m.Capacity; i++) if (m.Active[i] && m.Position[i] == p) found = i;
        return found;
    }

    // ---- (T), (A), (C) ----

    private void TimeRows()
    {
        NVector2 spot = FlatSpot(reach: 8);
        int killer = Soldier();
        var victims = new List<(int Slot, int Type, float Facing, NVector2 At)>();
        foreach ((int type, NVector2 off, float facing) in new[] { (Swinger, new NVector2(-4f, 0f), 2.4f), (Still, new NVector2(0f, 0f), -0.7f), (killer, new NVector2(4f, 0f), 0f) })
        {
            int v = Spawn(0, type, spot + off);
            Place(v, spot + off, facing);
            U.Hp[v] = 1;
            victims.Add((v, type, facing, spot + off));
        }
        // Their killers: enemy soldiers beside each, ordered to attack.
        foreach ((int v, _, _, NVector2 at) in victims)
        {
            int k = Spawn(1, killer, at + new NVector2(0f, 1.8f));
            Sim.Enqueue(Command.Attack(1, Handle(k), Handle(v), false));
        }
        var diedAt = new int[victims.Count];
        Array.Fill(diedAt, -1);
        var deathAt = new NVector2[victims.Count];
        var facingAt = new float[victims.Count];
        for (int t = 0; t < 200 && Array.IndexOf(diedAt, -1) >= 0; t++)
        {
            for (int k = 0; k < victims.Count; k++)
            {
                (int v, _, float facing, NVector2 at) = victims[k];
                if (diedAt[k] >= 0 || !U.Alive[v]) continue;
                Place(v, at, facing); // it stands still facing its way until the blow
                deathAt[k] = at;
                facingAt[k] = facing;
            }
            Tick();
            Draw(0.5f, 1f / 60f);
            for (int k = 0; k < victims.Count; k++) if (diedAt[k] < 0 && !U.Alive[victims[k].Slot]) diedAt[k] = W.TickNumber;
        }
        if (!Check(Array.IndexOf(diedAt, -1) < 0, $"(T) not every victim died: {string.Join(", ", diedAt)}")) return;
        var markers = new int[victims.Count];
        for (int k = 0; k < victims.Count; k++) markers[k] = MarkerAt(deathAt[k]);
        // Shown from the death's tick, for the marker's time, gone after.
        int life = DeathMarkers.UnitLifetimeTicks, last = 0;
        foreach (int d in diedAt) last = Math.Max(last, d);
        // Each marker is drawn from the tick its death was read; the first tick it is gone ends its time.
        var goneAt = new int[victims.Count];
        Array.Fill(goneAt, -1);
        int end = last + life + 5;
        while (W.TickNumber < end)
        {
            Tick();
            Draw(0.5f, 1f / 60f);
            for (int k = 0; k < victims.Count; k++)
                if (goneAt[k] < 0 && markers[k] >= 0 && Combat.MarkerShown(markers[k]) == 0) goneAt[k] = W.TickNumber;
        }
        var shownTicks = new int[victims.Count];
        for (int k = 0; k < victims.Count; k++) shownTicks[k] = goneAt[k] - diedAt[k];
        for (int k = 0; k < victims.Count; k++)
        {
            string id = Data.Units[victims[k].Type].Key;
            GD.Print($"(T) {id} died at tick {diedAt[k]}: marker {markers[k]}, drawn for {shownTicks[k]} ticks (the marker's time {life}), shown now {(markers[k] >= 0 ? Combat.MarkerShown(markers[k]) : -1)}");
            Check(markers[k] >= 0 && Math.Abs(shownTicks[k] - life) <= 1 && Combat.MarkerShown(markers[k]) == 0, $"(T) {id}: marker {markers[k]}, {shownTicks[k]} ticks against {life}");
        }
        // Again, for the drawn rows (A), (C): the same deaths given to the views as the sim raises them.
        UnitModels models = Units.Models!;
        for (int k = 0; k < victims.Count; k++)
        {
            (int v, int type, float facing, NVector2 at) = victims[k];
            int s = Spawn(0, type, at);
            Place(s, at, facing);
            EntityHandle h = Handle(s);
            U.Free(h);
            Combat.AddDeaths(W, new[] { new DeathEvent(h, false, type, 0, 1, at) }, W.TickNumber);
            int m = MarkerAt(at);
            string id = Data.Units[type].Key;
            if (type == killer)
            {
                float r = UnitViews.DrawnRadius(Data.Units[type]);
                float y = TerrainHeight.MaxUnder(W.Heightmap, at.X, at.Y, r * CombatViews.CorpseRimScale);
                var want = new Transform3D(Basis.FromScale(new Vector3(r, CombatViews.CorpseHeight, r)), new Vector3(at.X, y + CombatViews.CorpseHeight / 2f, at.Y));
                bool same = Combat.MarkerShown(m) == 1 && Combat.MarkerTransform(m) == want && Combat.WreckIndex(m) < 0;
                GD.Print($"(C) {id}'s corpse: the disc {Combat.MarkerShown(m) == 1}, its transform as M4-V2's rule {Combat.MarkerTransform(m) == want}, colour {Combat.CorpseColor(0)}");
                Check(same, $"(C) {id}'s corpse is not the disc it was");
                continue;
            }
            int wi = Combat.WreckIndex(m);
            if (!Check(m >= 0 && Combat.MarkerShown(m) == 3 && wi >= 0, $"(A) {id}: marker {m} shows {(m >= 0 ? Combat.MarkerShown(m) : -1)}, wreck {wi}")) continue;
            MultiMesh mm = Combat.WreckMesh(type)!;
            Transform3D xf = Combat.MarkerTransform(m);
            float tip = Mathf.RadToDeg(xf.Basis.Y.Normalized().AngleTo(Vector3.Up));
            // Its forward (the model's -Z) along the machine's facing, on the ground plane.
            Vector3 fwd = -xf.Basis.Z;
            float yawOff = Mathf.RadToDeg(MathF.Abs(Mathf.AngleDifference(MathF.Atan2(fwd.Z, fwd.X), facing)));
            Color custom = Combat.WreckShownColor(m);
            Color owner = Combat.WreckColor(0);
            var mat = (ShaderMaterial)Combat.GetNode<MultiMeshInstance3D>($"Wrecks{type}").MaterialOverride;
            float brightness = (float)mat.GetShaderParameter("brightness");
            float live = models.TeamMaterial(type, 0)!.GetShaderParameter("brightness").VariantType == Variant.Type.Nil ? 1f : (float)models.TeamMaterial(type, 0)!.GetShaderParameter("brightness");
            bool body = mm.Mesh == models.BodyMesh(type);
            int armTiles = 0;
            UnitModels.Atlas atlas = models.AtlasOf(type)!;
            Godot.Collections.Array arrays = mm.Mesh.SurfaceGetArrays(0);
            foreach (Vector2 uv in arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array())
                if (atlas.TileAt(uv) is "bucket" or "stone") armTiles++;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"(A) {id}'s wreck: tipped {tip:F1} deg, facing {yawOff:F2} deg off its machine's, owner colour on its instance {custom.R:F3} {custom.G:F3} {custom.B:F3} (player 0's {owner.R:F3} {owner.G:F3} {owner.B:F3}), brightness {brightness:F2} against the live model's {live:F2}, the body mesh {body} with {armTiles} vertices on the bucket and stone tiles"));
            Check(tip >= 15f && tip <= 20f && yawOff < 0.5f, $"(A) {id}: tipped {tip}, facing off {yawOff}");
            Check(custom.R == owner.R && custom.G == owner.G && custom.B == owner.B && owner != Combat.WreckColor(1), $"(A) {id}: colour {custom} vs {owner}");
            Check(MathF.Abs(brightness - CombatViews.CorpseShade) < 1e-6f && brightness < live, $"(A) {id}: brightness {brightness} vs live {live}");
            Check(body && armTiles == 0, $"(A) {id}: body mesh {body}, {armTiles} arm vertices");
        }
    }

    // ---- (R) ----

    private void SlopeRows()
    {
        Heightmap hm = W.Heightmap;
        UnitModels models = Units.Models!;
        foreach (int type in Rigid)
        {
            string id = Data.Units[type].Key;
            Vector3[] verts = BodyVerts(type);
            float s = Data.Units[type].Scale;
            Transform3D toRoot = models.BodyToRoot(type);
            float worst = 0f;
            string worstAt = "";
            int placements = 0;
            foreach ((NVector2 mid, NVector2 up, float half, float width) in Ramps())
            {
                NVector2 across = new(-up.Y, up.X);
                float axis = MathF.Atan2(up.Y, up.X);
                for (float a = -(half + 3f); a <= half + 3f; a += 0.25f)
                    for (int k = -2; k <= 2; k++)
                    {
                        NVector2 at = mid + up * a + across * (k * width / 5f);
                        if (!W.NavGrid.WorldToCell(at, out int px, out int py) || !W.NavGrid.IsPassable(px, py)) continue;
                        foreach (float facing in new[] { axis, axis + MathF.PI, axis + MathF.PI / 2f, axis + MathF.PI / 4f })
                        {
                            placements++;
                            float sink = Sink(verts, CombatViews.WreckTransform(hm, Units, type, s, toRoot, at, facing), at);
                            if (sink > worst) { worst = sink; worstAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing - axis):F0} off up"); }
                        }
                    }
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) {id}'s wreck on the (S) grid: {placements} placements, deepest vertex {worst:F3} m under the ground at {worstAt}"));
            Check(placements > 100 && worst <= 0.15f, $"(R) {id}: {worst} m under the ground at {worstAt}");
            // 2,000 seeded random placements on and beside the ramps: measured.
            var rng = new Random(3536 + type);
            var boxes = new List<(float, float, float, float)>();
            foreach ((NVector2 mid, NVector2 up, float half, float width) in Ramps())
            {
                NVector2 across = new(-up.Y, up.X);
                NVector2 p = mid + up * half + across * (width / 2f), q = mid - up * half - across * (width / 2f);
                boxes.Add((MathF.Min(p.X, q.X) - 4f, MathF.Min(p.Y, q.Y) - 4f, MathF.Max(p.X, q.X) + 4f, MathF.Max(p.Y, q.Y) + 4f));
            }
            float rWorst = 0f;
            string rAt = "";
            int n = 0, over = 0;
            while (n < 2000)
            {
                var b = boxes[rng.Next(boxes.Count)];
                var at = new NVector2(b.Item1 + (float)rng.NextDouble() * (b.Item3 - b.Item1), b.Item2 + (float)rng.NextDouble() * (b.Item4 - b.Item2));
                if (!W.NavGrid.WorldToCell(at, out int px, out int py) || !W.NavGrid.IsPassable(px, py)) continue;
                n++;
                float facing = (float)(rng.NextDouble() * Math.Tau);
                float sink = Sink(verts, CombatViews.WreckTransform(hm, Units, type, s, toRoot, at, facing), at);
                if (sink > 0.15f) over++;
                if (sink > rWorst) { rWorst = sink; rAt = string.Create(CultureInfo.InvariantCulture, $"({at.X:F2}, {at.Y:F2}) facing {Mathf.RadToDeg(facing):F0}"); }
            }
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"(R) {id}'s wreck at 2,000 seeded random placements on and beside the ramps (measured): deepest vertex {rWorst:F3} m under the ground at {rAt}, {over} over 0.15 m"));
        }
        // Through the views: a wreck on the first ramp's middle is drawn at WreckTransform.
        (NVector2 rm, NVector2 ru, _, _) = Ramps()[0];
        int slot = Spawn(0, Swinger, rm);
        float f = MathF.Atan2(ru.Y, ru.X) + 0.4f;
        Place(slot, rm, f);
        EntityHandle h = Handle(slot);
        U.Free(h);
        Combat.AddDeaths(W, new[] { new DeathEvent(h, false, Swinger, 0, 1, rm) }, W.TickNumber);
        int m = MarkerAt(rm);
        Transform3D want = CombatViews.WreckTransform(hm, Units, Swinger, Data.Units[Swinger].Scale, models.BodyToRoot(Swinger), rm, f);
        bool drawn = m >= 0 && Combat.WreckIndex(m) >= 0 && Combat.MarkerTransform(m).IsEqualApprox(want);
        GD.Print($"(R) a Catapult dying on a ramp's middle: its wreck drawn at the rule's transform {drawn} (the plane {Units.RulePlane(hm, new Vector3(rm.X, TerrainHeight.At(hm, rm.X, rm.Y), rm.Y), new Basis(Vector3.Up, UnitViews.Yaw(f)), Swinger)})");
        Check(drawn, "(R) the wreck on the ramp is not drawn at its transform");
    }

    // Every vertex of type `type`'s body mesh (its frame, scale 1).
    private Vector3[] BodyVerts(int type) => Units.Models!.BodyMesh(type)!.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();

    // The deepest vertex of the drawing `xf` under the ground joined to the centre `at` (a vertex beyond a wall skipped, as
    // the live machines' sweeps do).
    private float Sink(Vector3[] verts, Transform3D xf, NVector2 at)
    {
        Heightmap hm = W.Heightmap;
        float worst = 0f;
        foreach (Vector3 v in verts)
        {
            Vector3 p = xf * v;
            float ground = TerrainHeight.At(hm, p.X, p.Z);
            if (UnitViews.ReachedHeight(hm, at.X, at.Y, p.X, p.Z) != ground) continue;
            worst = Math.Max(worst, ground - p.Y);
        }
        return worst;
    }

    // ---- (P) ----

    private void PoolRows()
    {
        NVector2 spot = FlatSpot(reach: 10);
        Tick(); // the rows' own tick: earlier markers expire at another tick
        foreach ((string label, int count, bool mixed) in new[] { ("40 machines (Catapults and Rams)", 40, true), ("70 Catapults", 70, false) })
        {
            var deaths = new DeathEvent[count];
            int before = Combat.WrecksShown;
            for (int k = 0; k < count; k++)
            {
                int type = mixed && k % 2 == 1 ? Still : Swinger;
                var at = spot + new NVector2((k % 10) * 2.2f - 10f, (k / 10) * 2.6f - 8f + (mixed ? 0f : 0.3f));
                deaths[k] = new DeathEvent(new EntityHandle(0, 1), false, type, k % 2, 1 - k % 2, at);
            }
            Combat.AddDeaths(W, deaths, W.TickNumber);
            var used = new HashSet<(int, int)>();
            int wrecks = 0, discs = 0, twice = 0;
            for (int i = 0; i < Combat.Markers.Capacity; i++)
            {
                if (!Combat.Markers.Active[i] || Combat.Markers.ExpiresAt[i] != W.TickNumber + DeathMarkers.UnitLifetimeTicks) continue;
                if (Combat.MarkerShown(i) == 3)
                {
                    wrecks++;
                    if (!used.Add((Combat.Markers.Type[i], Combat.WreckIndex(i)))) twice++;
                }
                else if (Combat.MarkerShown(i) == 1) discs++;
            }
            int shownSwinger = Combat.WrecksShownOf(Swinger);
            GD.Print($"(P) {label} dying in one tick: {wrecks} wrecks, {discs} discs, {twice} instances drawn twice; Catapult wreck instances drawn {shownSwinger} of {CombatViews.WreckCapacity}");
            if (mixed) Check(wrecks == count && discs == 0 && twice == 0, $"(P) {label}: {wrecks} wrecks, {discs} discs, {twice} twice");
            else Check(shownSwinger == CombatViews.WreckCapacity && twice == 0 && wrecks + discs == count, $"(P) {label}: {shownSwinger} shown of {CombatViews.WreckCapacity}, {twice} twice, {wrecks} + {discs} of {count}");
            // Let them expire before the next row.
            int end = W.TickNumber + DeathMarkers.UnitLifetimeTicks + 1;
            while (W.TickNumber < end) Tick();
            Draw(0.5f, 0f);
            Check(Combat.WrecksShown == 0, $"(P) {label}: {Combat.WrecksShown} wrecks left after their time");
        }
    }

    // ---- (F) ----

    private void FogRows()
    {
        NVector2 spot = FlatSpot(reach: 8);
        // Nothing of player 0 has seen this spot (the match starts with no units): a Catapult of player 1 dies there unseen.
        int c = Spawn(1, Swinger, spot);
        Tick();
        EntityHandle h = Handle(c);
        U.Free(h);
        Combat.AddDeaths(W, new[] { new DeathEvent(h, false, Swinger, 1, 0, spot) }, W.TickNumber);
        Draw(0.5f, 0f);
        int m = MarkerAt(spot);
        bool held = m >= 0 && Combat.MarkerPending(m) && Combat.WreckIndex(m) < 0 && Combat.MarkerShown(m) == 0;
        // A player-0 unit walks up (placed): the spot comes into sight and the wreck is drawn.
        int seer = Spawn(0, Still, spot + new NVector2(5f, 0f));
        for (int t = 0; t < 8; t++) { Tick(); Draw(0.5f, 0f); }
        bool revealed = Combat.WreckIndex(m) >= 0 && Combat.MarkerShown(m) == 3;
        // It walks off: explored fog; the wreck stays drawn.
        Place(seer, spot + new NVector2(60f, 0f), 0f);
        for (int t = 0; t < 8; t++) { Tick(); Draw(0.5f, 0f); }
        W.NavGrid.WorldToCell(spot, out int sx, out int sy);
        bool explored = !W.Fog.IsVisible(0, sy * W.NavGrid.Width + sx) && W.Fog.IsExplored(0, sy * W.NavGrid.Width + sx) && Combat.WreckIndex(m) >= 0 && Combat.MarkerShown(m) == 3;
        var mat = (ShaderMaterial)Combat.GetNode<MultiMeshInstance3D>($"Wrecks{Swinger}").MaterialOverride;
        bool fogged = mat.GetShaderParameter("fog_tex").Obj is Texture2D;
        GD.Print($"(F) a wreck where the player never looked: held back, nothing drawn {held}; drawn once seen {revealed}; kept in explored fog {explored}; the wreck material reads the fog texture {fogged}");
        Check(held && revealed && explored && fogged, $"(F) held {held}, revealed {revealed}, explored {explored}, fog texture {fogged}");
    }

    // ---- (X) ----

    private void PlaceholderRow()
    {
        NVector2 spot = FlatSpot(reach: 8);
        int c = Spawn(0, Swinger, spot);
        EntityHandle h = Handle(c);
        U.Free(h);
        Combat.AddDeaths(W, new[] { new DeathEvent(h, false, Swinger, 0, 1, spot) }, W.TickNumber);
        int m = MarkerAt(spot);
        bool disc = m >= 0 && Combat.MarkerShown(m) == 1 && Combat.WreckMesh(Swinger) == null;
        GD.Print($"(X) with placeholder capsules a dead Catapult leaves the disc {disc}");
        Check(disc, "(X) a machine with placeholder capsules does not leave the disc");
    }
}
