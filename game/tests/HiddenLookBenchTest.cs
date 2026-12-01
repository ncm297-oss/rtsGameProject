using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Godot;
using Rts.Sim.Commands;
using NVector2 = System.Numerics.Vector2;

namespace Rts.Game.Tests;

/// <summary>
/// M8-V1 criterion 7 (rule 77): what the hidden look costs the unit views. On <see cref="M8TestData.Stealth"/>, crowds of
/// standing figures without fog: (A) 400 Laborers (no stealth: none hidden), (B) 200 Laborers and 200 Heavy Infantry (the
/// Heavies hidden after half a second), (C) 500 and 500. Per crowd, 300 frames at 60 frames a second and game speed 1: the
/// unit views' frame (<c>UnitViews._Process</c>: placing, the look, the crowd's clips) timed apart from the sim's ticks, and the
/// bytes it allocates (must be 0, from the frame the crowd stands: criterion 7's row). Windowed it also reads the root viewport's
/// measured render time (CPU and GPU) over 300 real frames with the crowd in view.
/// </summary>
/// <remarks>
/// A report, not a threshold (the machine is shared): <c>&amp; $env:GODOT --headless --path game res://tests/HiddenLookBenchTest.tscn</c>
/// prints "HIDDEN LOOK BENCH TEST PASS" when no frame allocated. Uses only what the base commit has, so the same file runs on the
/// base for the base-against-head rows (on the base the hidden Heavies are drawn as normal).
/// </remarks>
public partial class HiddenLookBenchTest : MachineSceneBase
{
    private const string Tag = "HIDDEN LOOK BENCH TEST";
    // The crowd's owner: the second seat, whose faction (not the Malazan) has no forest bonus, so only the stand-still Heavies hide.
    private const int BenchOwner = 1;

    public override async void _Ready()
    {
        UnitViews.UseModels = true;
        UnitModels.ModelRoot = "res://assets/models/";
        try
        {
            GetTree().Root.Size = new Vector2I(1152, 648);
            await Frames(1);
            Data = M8TestData.Stealth();
            int laborer = Data.FindUnit("malazan_laborer"), heavy = Data.FindUnit("malazan_heavy_infantry");
            foreach ((string label, int plain, int hidden) in new[] { ("(A) 400 figures, none hidden", 400, 0), ("(B) 400 figures, 200 hidden", 200, 200), ("(C) 1,000 figures, 500 hidden", 500, 500) })
            {
                StartMatch(fog: false, extra: new[] { "--players", "2" }, drive: true);
                await Crowd(label, laborer, plain, heavy, hidden);
                await EndMatch();
            }
        }
        catch (Exception ex)
        {
            Failures.Add($"exception: {ex}");
        }
        Finish(Tag);
    }

    private async Task Crowd(string label, int plainType, int plain, int hiddenType, int hidden)
    {
        var slots = new List<int>();
        int total = plain + hidden, side = (int)MathF.Ceiling(MathF.Sqrt(total));
        NVector2 centre = FlatSpot(0, 3);
        var cells = new List<NVector2>();
        for (int r = 0; r < 200 && cells.Count < total; r++)
            for (int dy = -r; dy <= r && cells.Count < total; dy++)
                for (int dx = -r; dx <= r && cells.Count < total; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    NVector2 p = centre + new NVector2(dx, dy) * 1.6f;
                    int cx = (int)(p.X / Rts.Sim.Map.MapConstants.CellSize), cy = (int)(p.Y / Rts.Sim.Map.MapConstants.CellSize);
                    if (W.NavGrid.IsPassable(cx, cy)) cells.Add(p);
                }
        for (int k = 0; k < cells.Count; k++)
        {
            // Every other unit hidden while there are hidden ones to place (the crowds here are half and half, or none hidden).
            Sim.Enqueue(Command.SpawnUnit(BenchOwner, k % 2 == 1 && k / 2 < hidden ? hiddenType : plainType, cells[k]));
            if (k % 50 == 49) Frame(1.0 / 20.0); // a tick a batch: the command queue takes a bounded number a tick

        }
        for (int f = 0; f < 4; f++) Frame(1.0 / 60.0);
        for (int i = 0; i < U.Capacity; i++) if (U.Alive[i]) slots.Add(i);
        for (int k = 0; k < slots.Count; k++)
        {
            Sim.Enqueue(Command.HoldPosition(BenchOwner, Handle(slots[k])));
            if (k % 50 == 49) Frame(1.0 / 20.0);
        }
        Camera.SetFocus(centre.X, centre.Y);
        // Allocation row: from the frame the crowd stands (its nodes made), through the Heavies hiding and their ease, 120 frames.
        for (int f = 0; f < 4; f++) Frame(1.0 / 60.0);
        long bytes = 0;
        for (int f = 0; f < 120; f++)
        {
            Runner.FixedFrameDelta = 1.0 / 60.0;
            Runner._Process(1.0 / 60.0);
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            Units._Process(1.0 / 60.0);
            bytes += GC.GetAllocatedBytesForCurrentThread() - b0;
        }
        int stealthed = 0;
        foreach (int s in slots) if (W.IsStealthed(s)) stealthed++;
        // The timed frames.
        var sw = new Stopwatch();
        var times = new double[300];
        for (int f = 0; f < times.Length; f++)
        {
            Runner.FixedFrameDelta = 1.0 / 60.0;
            Runner._Process(1.0 / 60.0);
            double before = sw.Elapsed.TotalMilliseconds;
            sw.Start();
            Units._Process(1.0 / 60.0);
            sw.Stop();
            times[f] = sw.Elapsed.TotalMilliseconds - before;
        }
        Array.Sort(times);
        double mean = sw.Elapsed.TotalMilliseconds / times.Length, median = times[times.Length / 2];
        string render = "";
        if (DisplayServer.GetName() != "headless")
        {
            Rid vp = GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(vp, true);
            Runner.ProcessMode = ProcessModeEnum.Inherit;
            Runner.FixedFrameDelta = 0.0;
            await Frames(30);
            double cpu = 0, gpu = 0;
            for (int f = 0; f < 300; f++)
            {
                await Frames(1);
                cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp);
                gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp);
            }
            Runner.ProcessMode = ProcessModeEnum.Disabled;
            render = string.Create(CultureInfo.InvariantCulture, $"; render (windowed, 300 real frames): CPU {cpu / 300:F3} ms, GPU {gpu / 300:F3} ms a frame");
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"{label}: {slots.Count} units ({stealthed} Stealthed); the unit views' frame mean {mean:F3} ms, median {median:F3} ms, worst {times[^1]:F3} ms over {times.Length} frames; {bytes} bytes over 120 frames{render}"));
        Check(slots.Count == total, $"{label}: {slots.Count} of {total} units placed");
        Check(stealthed == hidden, $"{label}: {stealthed} Stealthed, want {hidden}");
        Check(bytes == 0, $"{label}: the unit views allocated {bytes} bytes over 120 frames");
    }

    private void Frame(double dt)
    {
        Runner.FixedFrameDelta = dt;
        Runner._Process(dt);
        Units._Process(dt);
    }
}
