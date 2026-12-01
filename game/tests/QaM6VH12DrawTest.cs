using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;
using Rts.Sim;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Pathfinding;
using Rts.Sim.Replays;
using Rts.Sim.Save;
using Rts.Sim.ViewApi;

namespace Rts.Game.Tests;

/// <summary>
/// QA for M6-VH12 (BUG-1790's three-sided half): <c>Match.ResultFor</c> reads <c>World.StoodAtDraw</c>, with three and four
/// seats, on plain sims (QaM6VH10DrawTest's lockstep: the live sim, a replay twin fed the recorded commands, and every sim
/// loaded from a save on the way, compared on every tick by state hash and every seat's result). On the tick the match is
/// drawn every sim's stood seats must be exactly the seats that built and are not defeated. Rows:
/// <list type="bullet">
/// <item>three seats free-for-all: draw, then seat 0 falls, then seat 1 falls: Draw for all three (saves after the draw and
/// after each fall).</item>
/// <item>three seats: seat 2 out before the draw, draw, then seat 0 out after it: Draw, Draw, Defeat.</item>
/// <item>four seats free-for-all: seat 3 out before, draw, seats 0 and 1 out after: Draw, Draw, Draw, Defeat.</item>
/// <item>four seats, teams 1 1 0 0 (three sides): seat 2 out before, draw, seat 3 out after, then seat 0 (its ally stands):
/// Draw, Draw, Defeat, Draw.</item>
/// <item>the race: three seats, seat 0's fall timed from 8 ticks before the draw would come to 8 after (13 rows): a fall
/// before it resets the clock (no seat falls on the draw tick) and reads Defeat once the others draw; a fall after it reads
/// Draw; a save on each side of the fall.</item>
/// </list>
/// Headless: <c>&amp; $env:GODOT --headless --path game res://tests/QaM6VH12DrawTest.tscn</c>; prints "QA M6-VH12 DRAW TEST
/// PASS" or FAIL lines, exit 0 / 1.
/// </summary>
public partial class QaM6VH12DrawTest : Node
{
    private const int DrawSeconds = 20;
    private const int Wait = DrawSeconds * SimConstants.TicksPerSecond;

    private readonly List<string> _failures = new();
    private readonly List<string> _notes = new();
    private string _root = "";
    private GameData _data = null!;

    private readonly List<(string Name, Simulation Sim)> _sims = new();
    private ReplayRecorder _recorder = null!;
    private string _row = "";
    private int _rowMismatches;

    public override async void _Ready()
    {
        _root = Path.GetFullPath(ProjectSettings.GlobalizePath($"user://qam6vh12draw-{OS.GetProcessId()}"));
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            _data = DataLoader.LoadAll(Forge()).Data!;
            ThreeDrawThenTwoFall();
            ThreeOneBeforeOneAfter();
            FourFfaOneBeforeTwoAfter();
            FourThreeSides();
            Race();
        }
        catch (Exception ex)
        {
            _failures.Add($"exception in row '{_row}': {ex}");
        }
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        foreach (string n in _notes) GD.Print($"  note: {n}");
        foreach (string f in _failures.Take(60)) GD.Print($"QA M6-VH12 DRAW TEST FAIL: {f}");
        if (_failures.Count == 0) GD.Print("QA M6-VH12 DRAW TEST PASS");
        SceneExit.Quit(this, _failures.Count == 0 ? 0 : 1);
    }

    private const MatchOutcome D = MatchOutcome.Draw, L = MatchOutcome.Defeat, N = MatchOutcome.None;

    // ---- rows ----

    private void ThreeDrawThenTwoFall()
    {
        Begin("3 ffa: draw, then seats 0 and 1 fall", Seats(0, 0, 0));
        Halls((0, 1, 1), (1, 3, 1), (2, 2, 3));
        UntilLive(w => w.MatchDrawn, Wait + 40, "the draw");
        Expect("at the draw", D, D, D);
        SaveAndLoad("after the draw");
        KnockOut(killer: 2, victim: 0);
        UntilLive(w => w.IsDefeated(0), 4000, "seat 0's fall");
        Run(3);
        SaveAndLoad("after seat 0's fall");
        Expect("seat 0 out after the draw", D, D, D);
        KnockOut(killer: 2, victim: 1);
        UntilLive(w => w.IsDefeated(1), 4000, "seat 1's fall");
        Run(3);
        SaveAndLoad("after seat 1's fall");
        Run(40);
        Expect("seats 0 and 1 out after the draw", D, D, D);
        End();
    }

    private void ThreeOneBeforeOneAfter()
    {
        Begin("3 ffa: seat 2 out before, seat 0 after", Seats(0, 0, 0));
        Halls((0, 1, 1), (1, 3, 1), (2, 2, 3));
        KnockOut(killer: 1, victim: 2);
        UntilLive(w => w.IsDefeated(2), 4000, "seat 2's fall");
        SaveAndLoad("seat 2 out, before the draw");
        Expect("seat 2 out", N, N, L);
        UntilLive(w => w.MatchDrawn, 2 * Wait + 400, "the draw");
        SaveAndLoad("at the draw");
        KnockOut(killer: 1, victim: 0);
        UntilLive(w => w.IsDefeated(0), 4000, "seat 0's fall");
        Run(3);
        SaveAndLoad("after seat 0's fall");
        Run(40);
        Expect("2 out before, 0 after", D, D, L);
        End();
    }

    private void FourFfaOneBeforeTwoAfter()
    {
        Begin("4 ffa: seat 3 out before, seats 0 and 1 after", Seats(0, 0, 0, 0));
        Halls((0, 1, 1), (1, 3, 1), (2, 1, 3), (3, 3, 3));
        KnockOut(killer: 2, victim: 3);
        UntilLive(w => w.IsDefeated(3), 4000, "seat 3's fall");
        UntilLive(w => w.MatchDrawn, 2 * Wait + 400, "the draw");
        SaveAndLoad("after the draw");
        KnockOut(killer: 2, victim: 0);
        UntilLive(w => w.IsDefeated(0), 4000, "seat 0's fall");
        KnockOut(killer: 2, victim: 1);
        UntilLive(w => w.IsDefeated(1), 4000, "seat 1's fall");
        Run(3);
        SaveAndLoad("after both falls");
        Run(40);
        Expect("3 out before, 0 and 1 after", D, D, D, L);
        End();
    }

    private void FourThreeSides()
    {
        Begin("4 seats teams 1 1 0 0: seat 2 out before, then team 1 (seats 0, 1) after", Seats(1, 1, 0, 0));
        Halls((0, 1, 1), (1, 1, 3), (2, 3, 1), (3, 3, 3));
        KnockOut(killer: 3, victim: 2);
        UntilLive(w => w.IsDefeated(2), 4000, "seat 2's fall");
        UntilLive(w => w.MatchDrawn, 2 * Wait + 400, "the draw");
        SaveAndLoad("after the draw");
        KnockOut(killer: 3, victim: 0);
        UntilLive(w => w.IsDefeated(0), 4000, "seat 0's fall");
        Run(3);
        SaveAndLoad("after seat 0's fall");
        Expect("2 out before, 0 after (its ally stands)", D, D, L, D);
        KnockOut(killer: 3, victim: 1);
        UntilLive(w => w.IsDefeated(1), 4000, "seat 1's fall");
        Run(3);
        SaveAndLoad("after seat 1's fall");
        Run(40);
        Expect("2 out before, the whole of team 1 after", D, D, L, D);
        End();
    }

    // Seat 0's fall timed round the tick the draw would come: calibrate how long a knock-out takes, then start it so the fall
    // lands `off` ticks from the draw's tick.
    private void Race()
    {
        Begin("race calibration", Seats(0, 0, 0));
        Halls((0, 1, 1), (1, 3, 1), (2, 2, 3));
        int t0 = Live.TickNumber;
        KnockOut(killer: 1, victim: 0);
        UntilLive(w => w.IsDefeated(0), 4000, "calibration fall");
        int took = Live.TickNumber - t0;
        _notes.Add($"race: a knock-out takes {took} ticks from the call to the fall");
        int before = 0, after = 0;
        for (int off = -8; off <= 8; off++)
        {
            int at = Wait - took + off;
            if (at < 1) { _notes.Add($"race: offset {off} needs a clock of {at}: skipped"); continue; }
            Begin($"race offset {off}", Seats(0, 0, 0));
            Halls((0, 1, 1), (1, 3, 1), (2, 2, 3));
            UntilLive(w => w.DrawClock >= at, Wait + 40, $"clock {at}");
            int drawWouldBe = Live.TickNumber + (Wait - Live.World.DrawClock);
            KnockOut(killer: 1, victim: 0);
            int fall = -1, drawn = -1;
            for (int i = 0; i < 4000 && (fall < 0 || drawn < 0); i++)
            {
                if (fall < 0 && Live.TickNumber == drawWouldBe - 2) SaveAndLoad("2 ticks before the draw would come");
                Step();
                if (fall < 0 && Live.World.IsDefeated(0)) { fall = Live.TickNumber; SaveAndLoad("the fall's tick"); }
                if (drawn < 0 && Live.World.MatchDrawn) { drawn = Live.TickNumber; SaveAndLoad("the draw's tick"); }
                if (Live.TickNumber > drawWouldBe + Wait + 200 && drawn < 0) break;
            }
            Run(10);
            World w = Live.World;
            bool stood = w.StoodAtDraw(0);
            if (fall < drawn) before++; else after++;
            Check(fall >= 0 && drawn >= 0 && fall != drawn, $"{_row}: fall {fall}, draw {drawn} (want both, never the same tick)");
            Check(stood == (fall > drawn), $"{_row}: fall {fall}, draw {drawn}, stood {stood}");
            Expect($"fall {fall}, draw {drawn}", stood ? D : L, D, D);
            _notes.Add($"{_row}: draw would come at {drawWouldBe}, fell {fall}, drawn {drawn}, stood {stood}, results {Results(w)}");
            End();
        }
        Check(before > 0 && after > 0, $"race: falls before the draw {before}, after {after} (want both sides covered)");
    }

    private static string Results(World w) => string.Join(" ", Enumerable.Range(0, w.Config.PlayerCount).Select(p => Match.ResultFor(w, p).ToString()));

    // ---- lockstep machinery (QaM6VH10DrawTest's, plus the stood-seats check on the draw tick) ----

    private Simulation Live => _sims[0].Sim;

    private void Begin(string row, ImmutableArray<PlayerSeat> seats)
    {
        _row = row;
        _rowMismatches = 0;
        _sims.Clear();
        var config = new SimConfig(7, seats.Length, 512, 4096) { Data = _data, Seats = seats };
        var live = new Simulation(config);
        _recorder = new ReplayRecorder(live, checkpointInterval: 20);
        _sims.Add(("live", live));
        _sims.Add(("replay", new Simulation(config)));
    }

    private void End()
    {
        Replay replay = _recorder.ToReplay();
        ReplayResult r = ReplayPlayer.Run(replay, _data);
        Check(r.Ok, $"{_row}: ReplayPlayer.Run {r.Error} at tick {r.Tick}");
        _notes.Add($"{_row}: {_sims.Count} sims to tick {Live.TickNumber} (drawn {Live.World.MatchDrawn}), results [{Results(Live.World)}], replay {r.Error} ({r.TicksRun} ticks)");
    }

    private void Enqueue(Command c)
    {
        foreach ((_, Simulation s) in _sims) s.Enqueue(c);
    }

    private void Step()
    {
        bool wasDrawn = Live.World.MatchDrawn;
        foreach ((_, Simulation s) in _sims) s.Tick();
        World lw = Live.World;
        if (!wasDrawn && lw.MatchDrawn)
            foreach ((string name, Simulation s) in _sims)
                for (int p = 0; p < lw.Config.PlayerCount; p++)
                {
                    bool want = s.World.EverBuilt(p) && !s.World.IsDefeated(p);
                    Check(s.World.StoodAtDraw(p) == want, $"{_row}: draw tick {lw.TickNumber}: '{name}' seat {p} stood {s.World.StoodAtDraw(p)}, built and standing {want}");
                }
        ulong hash = Live.StateHash();
        for (int k = 1; k < _sims.Count; k++)
        {
            (string name, Simulation s) = _sims[k];
            bool same = s.TickNumber == Live.TickNumber && s.StateHash() == hash;
            for (int p = 0; p < lw.Config.PlayerCount && same; p++)
                same = Match.ResultFor(s.World, p) == Match.ResultFor(lw, p) && s.World.StoodAtDraw(p) == lw.StoodAtDraw(p);
            if (!same && _rowMismatches++ < 3)
                _failures.Add($"{_row}: tick {Live.TickNumber}: '{name}' differs from live (hash {s.StateHash():X16} vs {hash:X16}; results {Results(s.World)} / {Results(lw)})");
        }
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) Step();
    }

    private void UntilLive(Func<World, bool> done, int limit, string what)
    {
        for (int i = 0; i < limit && !done(Live.World); i++) Step();
        if (!done(Live.World)) throw new InvalidOperationException($"{what} not reached by tick {Live.TickNumber}");
    }

    private void SaveAndLoad(string when)
    {
        using var stream = new MemoryStream();
        if (!Check(Live.TrySave(stream, out SaveError saveError), $"{_row}: save {when}: {saveError}")) return;
        stream.Position = 0;
        if (!Check(Simulation.TryLoad(_data, stream, out Simulation? loaded, out SaveError loadError), $"{_row}: load {when}: {loadError}")) return;
        World lw = loaded!.World, w = Live.World;
        for (int p = 0; p < w.Config.PlayerCount; p++)
            Check(Match.ResultFor(lw, p) == Match.ResultFor(w, p) && lw.StoodAtDraw(p) == w.StoodAtDraw(p),
                $"{_row}: loaded {when}: seat {p} reads {Match.ResultFor(lw, p)} (stood {lw.StoodAtDraw(p)}), live {Match.ResultFor(w, p)} (stood {w.StoodAtDraw(p)})");
        Check(loaded.StateHash() == Live.StateHash(), $"{_row}: loaded {when}: hash differs");
        _sims.Add(($"loaded {when}", loaded));
    }

    private void Expect(string when, params MatchOutcome[] want)
    {
        foreach ((string name, Simulation s) in _sims)
            for (int p = 0; p < want.Length; p++)
            {
                MatchOutcome got = Match.ResultFor(s.World, p);
                Check(got == want[p], $"{_row}, {when}: '{name}' seat {p} reads {got}, want {want[p]} (tick {s.TickNumber})");
            }
    }

    private ImmutableArray<PlayerSeat> Seats(params int[] teams)
    {
        int faction = _data.FindFaction("malazan");
        return teams.Select(t => new PlayerSeat(faction, SeatController.Human, AiDifficulty.Normal, t)).ToImmutableArray();
    }

    private void Halls(params (int Player, int Qx, int Qy)[] at)
    {
        World w = Live.World;
        NavGrid g = w.NavGrid;
        int before = w.Buildings.Count;
        foreach ((int p, int qx, int qy) in at)
        {
            int hall = DefeatStaging.Hall(_data, w, p);
            int anchor = DefeatStaging.Anchor(w, p, hall, g.Width * qx / 4, g.Height * qy / 4);
            Enqueue(Command.SpawnBuilding(p, hall, g.CellCenter(anchor % g.Width, anchor / g.Width)));
        }
        Run(3);
        Check(w.Buildings.Count == before + at.Length, $"{_row}: {w.Buildings.Count - before} halls placed (want {at.Length})");
    }

    private void KnockOut(int killer, int victim)
    {
        World w = Live.World;
        NavGrid g = w.NavGrid;
        BuildingStore b = w.Buildings;
        EntityHandle hall = default;
        for (int i = 0; i < b.Capacity; i++) if (b.Alive[i] && b.Owner[i] == victim) { hall = new EntityHandle(i, b.Generation[i]); break; }
        if (hall == default) throw new InvalidOperationException($"seat {victim} has no building");
        int cell = b.Cell[hall.Index];
        int siege = StartBase.UnitOfSlot(_data, w.FactionOf(killer), UnitSlot.Siege);
        for (int i = 0; i < 8; i++)
        {
            int x = Math.Clamp(cell % g.Width - 4 + i % 4 * 2, 0, g.Width - 1), y = Math.Clamp(cell / g.Width - 5 - i / 4 * 2, 0, g.Height - 1);
            int c = FlowField.NearestPassable(g, y * g.Width + x);
            Enqueue(Command.SpawnUnit(killer, siege, g.CellCenter(c % g.Width, c / g.Width)));
        }
        Run(2);
        foreach (EntityHandle u in DefeatStaging.UnitsOf(w, killer))
            if (w.Units.TypeId[u.Index] == siege) Enqueue(Command.Attack(killer, u, hall, isBuilding: true));
    }

    private string Forge()
    {
        string from = ProjectSettings.GlobalizePath("res://data"), to = Path.Combine(_root, "data");
        if (Directory.Exists(to)) Directory.Delete(to, true);
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
        string rules = Path.Combine(to, "common", "rules.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(rules))!;
        foreach (JsonNode? preset in root["startingResources"]!.AsArray())
            if ((string?)preset!["id"] == StartingResourcesDef.StandardId) preset["gold"] = 0;
        root["draw"] = new JsonObject { ["afterSeconds"] = DrawSeconds };
        File.WriteAllText(rules, root.ToJsonString());
        DataLoadResult loaded = DataLoader.LoadAll(to);
        if (!loaded.Ok) throw new InvalidOperationException($"the copy failed to load: {string.Join("; ", loaded.Errors.Take(5))}");
        return to;
    }

    private bool Check(bool ok, string message)
    {
        if (!ok) _failures.Add(message);
        return ok;
    }
}
