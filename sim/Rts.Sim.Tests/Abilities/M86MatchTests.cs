using System.Numerics;
using Rts.Sim.Abilities;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;
using Rts.Sim.Tests.Save;
using Xunit.Abstractions;

namespace Rts.Sim.Tests;

/// <summary>
/// M8-6 criterion 6: a 2,000-tick match on test data that uses A, B, C and D together, twice (twins hash-equal after every
/// tick), with a save taken while a shot that lost its teleported victim is in flight, loaded and continued beside the run
/// (hash-equal after every tick to the end). (The flat scene is hand-built, so it has no replay; the golden replay's file is
/// untouched and its own test plays it.) Player 0 is a Normal Malazan computer player
/// whose four Cadre Mages hold <c>zz_test_keep_wraiths</c> (a spawn-only summon of the summoned-slot Wraith that requires
/// its Garrison Keep: met from the start) and cast it by the G8 rule; player 1 is scripted: its four Mages cast the quick
/// test teleport at a random point whenever ready (D: player 0's Crossbowmen shoot at them) and try the locked summon (B:
/// refused). Both sides have six Crossbowmen in the middle of the flat scene, the two lines 12-16 m apart (within the bolt's 15 m).
/// </summary>
public class M86MatchTests
{
    private const int Ticks = 2000;
    private const string KeepWraiths = "zz_test_keep_wraiths";
    private readonly ITestOutputHelper _out;

    public M86MatchTests(ITestOutputHelper output) => _out = output;

    private static readonly Lazy<GameData> s_data = new(() => SummonedSlotScenes.DataWith(dir =>
    {
        TeleportScenes.AddTo(dir);
        SummonedSlotScenes.PutAbility(dir, "malazan", SummonedSlotScenes.Summon(KeepWraiths, SummonedSlotScenes.Wraith, 2, 3, 0.5, 4, "malazan_garrison_keep"));
        dir.SetUnitField("malazan", SummonedSlotScenes.MageKey, "abilities",
            $"[\"{KeepWraiths}\", \"{TeleportScenes.Quick}\", \"{SummonedSlotScenes.LockedTech}\"]");
    }));

    private static GameData D => s_data.Value;

    private static Simulation NewSim(ulong seed)
    {
        PlayerSeat[] seats = { new(D.FindFaction("malazan"), SeatController.Ai, AiDifficulty.Normal), new(D.FindFaction("malazan"), SeatController.Human, AiDifficulty.Normal) };
        Simulation sim = AiScenes.Flat(seats, D, seed: seed, combat: true);
        NavGrid g = sim.World.NavGrid;
        int mage = D.FindUnit(SummonedSlotScenes.MageKey), bow = D.FindUnit("malazan_crossbowman");
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 10; k++)
            {
                int x = 32 + (p == 0 ? -3 : 3) + (k % 2) * (p == 0 ? -1 : 1), y = 26 + k;
                sim.Enqueue(Command.SpawnUnit(p, k < 4 ? mage : bow, g.CellCenter(x, y)));
            }
        return sim;
    }

    /// <summary>Player 1's commands this tick (see the type's summary), read off <paramref name="sim"/>.</summary>
    private static void Orders(Simulation sim, ref SimRng rng, List<Command> into)
    {
        into.Clear();
        World w = sim.World;
        UnitStore u = w.Units;
        int mage = D.FindUnit(SummonedSlotScenes.MageKey);
        int quick = TeleportScenes.Slot(D, mage, TeleportScenes.Quick), locked = TeleportScenes.Slot(D, mage, SummonedSlotScenes.LockedTech);
        float edge = w.NavGrid.Width * MapConstants.CellSize - 1f;
        for (int i = 0; i < u.Capacity; i++)
        {
            if (!u.Alive[i] || u.Owner[i] != 1 || u.TypeId[i] != mage || u.CastAbility[i] >= 0) continue;
            var h = new EntityHandle(i, u.Generation[i]);
            if (sim.TickNumber % 97 == 5) into.Add(Command.UseAbility(1, h, locked, u.Position[i]));
            if (sim.TickNumber + 1 < u.AbilityReadyTick[i * DataLimits.MaxUnitAbilities + quick]) continue;
            Vector2 to = u.Position[i] + new Vector2(rng.NextInt(-700, 701) / 100f, rng.NextInt(-700, 701) / 100f);
            into.Add(Command.UseAbility(1, h, quick, Vector2.Clamp(to, new Vector2(1f, 1f), new Vector2(edge, edge))));
        }
    }

    private static int LostShots(World w)
    {
        ProjectileStore p = w.Projectiles;
        int n = 0;
        for (int k = 0; k < p.Capacity; k++)
            if (p.Alive[k] && !p.VictimIsBuilding[k] && p.Victim[k].Generation == Combat.ProjectileSystem.LostVictimGeneration) n++;
        return n;
    }

    private static int Resolves(World w, int ability, int owner)
    {
        int n = 0;
        foreach (AbilityEvent e in w.AbilityEvents)
            if (e.Resolved && !e.Dropped && e.Ability == ability && e.Owner == owner) n++;
        return n;
    }

    [Theory]
    [InlineData(2UL)]
    [InlineData(7UL)]
    public void AMatchUsingAllFour_Twins_AndASaveWithALostShotInFlight_HashEqual(ulong seed)
    {
        Simulation a = NewSim(seed), b = NewSim(seed);
        Simulation? saved = null;
        int savedAt = -1, teleports = 0, summons = 0, lockedCasts = 0, lostSeen = 0, wraithsSeen = 0;
        int quick = D.FindAbility(TeleportScenes.Quick), keep = D.FindAbility(KeepWraiths), locked = D.FindAbility(SummonedSlotScenes.LockedTech);
        int wraith = SummonedSlotScenes.WraithType(D);
        var rng = new SimRng(seed, 861);
        var commands = new List<Command>();
        for (int t = 0; t < Ticks; t++)
        {
            Orders(a, ref rng, commands);
            foreach (Command c in commands)
            {
                a.Enqueue(c);
                b.Enqueue(c);
                saved?.Enqueue(c);
            }
            a.Tick();
            b.Tick();
            saved?.Tick();
            ulong hash = a.StateHash();
            Assert.True(b.StateHash() == hash, $"seed {seed}: twins differ after tick {t}");
            Assert.True(saved == null || saved.StateHash() == hash, $"seed {seed}: the copy saved after tick {savedAt} differs after tick {t}");
            teleports += Resolves(a.World, quick, 1);
            summons += Resolves(a.World, keep, 0);
            lockedCasts += Resolves(a.World, locked, 1);
            int lost = LostShots(a.World);
            lostSeen += lost;
            for (int i = 0; i < a.World.Units.Capacity; i++)
                if (a.World.Units.Alive[i] && a.World.Units.TypeId[i] == wraith) wraithsSeen = Math.Max(wraithsSeen, 1);
            if (saved == null && lost > 0)
            {
                byte[] bytes = SaveTestRun.Save(a);
                saved = SaveTestRun.Load(D, bytes);
                Assert.True(bytes.AsSpan().SequenceEqual(SaveTestRun.Save(saved)), "save -> load -> save differs");
                Assert.Equal(hash, saved.StateHash());
                savedAt = t;
            }
        }
        _out.WriteLine($"seed {seed}: {teleports} teleports, {summons} AI summons, {lockedCasts} locked casts, {lostSeen} lost-shot ticks, saved after tick {savedAt}; "
            + $"units left {a.World.Units.Count}, kills {a.World.Kills[0]}/{a.World.Kills[1]}");
        Assert.True(teleports >= 5, $"only {teleports} teleports"); // 9 and 27 measured (seeds 7, 2): the Mages die in the brawl
        Assert.True(summons >= 1 && wraithsSeen > 0, "the computer player never summoned its Wraiths");
        Assert.Equal(0, lockedCasts);
        Assert.True(saved != null, "no shot lost its victim in flight: the save point was never reached");
    }
}
