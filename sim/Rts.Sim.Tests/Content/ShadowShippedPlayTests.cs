using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Abilities;
using Rts.Sim.Combat;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Economy;
using Rts.Sim.Entities;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D44 (scope E): each Shadow mechanic played on the shipped files (<see cref="TestSim.Data"/>, no copy), held to the number
/// shadow.md gives it. The expectations are read from the page (the faction bonus block, the Unit notes, the Abilities bullets,
/// the Summoned unit and Buildings tables) and the scenes' units from the loaded data, so no number is typed twice; and each row
/// runs again on a copy of the data with one of its numbers changed (<see cref="Mutants"/>), where it must go red.
/// <list type="bullet">
/// <item>Forest stealth: a Thrall, an Edur Warrior and an Aptorian Stalker beside a tree are Stealthed again exactly the page's
/// delay after their last blow lands; the Edur Ram never; a summoned Wraith never; a Thrall chopping stays hidden.</item>
/// <item>Shadowed: a Shadow Archer in the open is Stealthed the page's delay after it last moved, and a move ends it; its first
/// shot from hiding deals the page's bonus, its second does not.</item>
/// <item>Pack Hunter: 0 / 1 / 3 / 5 other Hounds within the reach give the page's step per Hound up to its cap.</item>
/// <item>The limit: with the page's number alive or queued the next Hound is refused (<see cref="TrainError.LimitReached"/>),
/// nothing paid; one fewer is accepted.</item>
/// <item>Shadow-step: the caster and its own units within the radius land at a point at the page's range with their
/// formation; the siege slot stays.</item>
/// <item>Summon Wraiths: refused before Wraith-binding, nothing spent; after it, the page's count of free Wraiths that take no
/// population, cannot be trained and are gone after the page's lifetime; after the Forge's two Armor upgrades a Wraith has
/// the page's armor plus docs/02's two.</item>
/// <item>The Shadow Spire detects a hidden unit inside the page's detector radius and not beyond it.</item>
/// </list>
/// </summary>
public class ShadowShippedPlayTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Tps = SimConstants.TicksPerSecond;
    private const RegexOptions Opts = RegexOptions.CultureInvariant;

    private const string Faction = "shadow";
    private const string Thrall = "shadow_thrall", Warrior = "shadow_edur_warrior", Archer = "shadow_archer", Stalker = "shadow_aptorian_stalker";
    private const string Sorcerer = "shadow_krisnan_sorcerer", Ram = "shadow_edur_ram", Hound = "shadow_hound", Wraith = "shadow_wraith";

    // ---------- the page's numbers ----------

    private static string[] Page() => PageTables.FactionLines(Faction);

    private static string Section(string heading)
    {
        string[] lines = Page();
        int h = PageTables.Heading(lines, heading, "shadow.md");
        int end = Array.FindIndex(lines, h + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        return string.Join(" ", lines[h..(end < 0 ? lines.Length : end)].Select(l => l.Trim())).Replace("**", "");
    }

    private static double Num(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    private static Match Must(Regex r, string text, string what)
    {
        Match m = r.Match(text);
        Assert.True(m.Success, $"shadow.md: no {what} ('{r}')");
        return m;
    }

    /// <summary>The "Faction bonus" block: <c>"forestStealth": { ... }</c> as the page writes it.</summary>
    private static JsonObject ForestBlock()
    {
        string line = Page().Single(l => l.TrimStart().StartsWith("\"forestStealth\":", StringComparison.Ordinal));
        return JsonNode.Parse("{" + line + "}")!["forestStealth"]!.AsObject();
    }

    private static int ForestDelayTicks => (int)Math.Round((double)ForestBlock()["delay"]! * Tps);

    private static string[] ForestExcept => ForestBlock()["exceptSlots"]!.AsArray().Select(n => (string)n!).ToArray();

    /// <summary>The Archer's note: "becomes Stealthed after 3 s without moving or attacking".</summary>
    private static int StillDelayTicks =>
        (int)Math.Round(Num(Must(new Regex(@"Stealthed after (?<n>\d+(?:\.\d+)?) s without moving", Opts), Section("## Units"), "stand-still delay").Groups["n"].Value) * Tps);

    /// <summary>The Archer's note: "The first shot from stealth deals +50% damage".</summary>
    private static double FirstShotBonus =>
        Num(Must(new Regex(@"first shot from stealth deals \+(?<n>\d+)% damage", Opts), Section("## Units"), "first-shot bonus").Groups["n"].Value) / 100.0;

    /// <summary>The Hound's note: "+10% damage for each other Hound of Shadow within 8 m (max +30%)": (step, reach, cap).</summary>
    private static (double Step, double Reach, int Cap) Pack
    {
        get
        {
            Match m = Must(new Regex(@"\+(?<s>\d+)% damage for each other Hound of Shadow within (?<r>\d+(?:\.\d+)?) m \(max \+(?<c>\d+)%\)", Opts), Section("## Units"), "Pack Hunter");
            double step = Num(m.Groups["s"].Value) / 100.0;
            return (step, Num(m.Groups["r"].Value), (int)Math.Round(Num(m.Groups["c"].Value) / Num(m.Groups["s"].Value)));
        }
    }

    /// <summary>The Hound's note: "At most 7 Hounds alive".</summary>
    private static int Limit => (int)Num(Must(new Regex(@"At most (?<n>\d+) Hounds alive", Opts), Section("## Units"), "Hound limit").Groups["n"].Value);

    /// <summary>The Shadow-step bullet's fields (range, radius, the teleport's excepted slots).</summary>
    private static (float Range, float Radius, string[] Except) Step
    {
        get
        {
            (JsonObject f, List<string> problems) = ShadowStepPagePinTests.PageFields(Page());
            Assert.Empty(problems);
            string[] except = f["effects"]![0]!["exceptSlots"]?.AsArray().Select(n => (string)n!).ToArray() ?? Array.Empty<string>();
            return ((float)(double)f["range"]!, (float)(double)f["radius"]!, except);
        }
    }

    /// <summary>The Summon Wraiths bullet: its spawn's count and lifetime (ticks) and the tech it requires.</summary>
    private static (int Count, int LifetimeTicks, string Tech) Summon
    {
        get
        {
            (JsonObject f, List<string> problems) = ShadowSummonPage.SummonFields(Page());
            Assert.Empty(problems);
            JsonNode spawn = f["effects"]![0]!;
            return ((int)(double)spawn["count"]!, (int)Math.Round((double)spawn["lifetime"]! * Tps), (string)f["requires"]![0]!);
        }
    }

    /// <summary>The Wraith's armor in the "Summoned unit" table plus docs/02 "Forge upgrades"' Armor total ("+1 / +2 armor ...").</summary>
    private static int WraithArmorUpgraded
    {
        get
        {
            (string[] header, string[] row) = ShadowSummonPage.WraithTableRow(Page());
            string[] armor = FactionPage.DocTable(Path.Combine("docs", "02-game-design.md"), "Forge upgrades", 3).Single(r => r[0] == "Armor");
            Match m = Must(new Regex(@"^\+\d+ / \+(?<n>\d+) armor", Opts), armor[1], "docs/02 Armor total");
            return (int)Num(ShadowSummonPage.Cell(header, row, "Armor")) + (int)Num(m.Groups["n"].Value);
        }
    }

    /// <summary>The Buildings table's Shadow Spire: "detector 16 m".</summary>
    private static float SpireDetector
    {
        get
        {
            string[] row = FactionPage.Table(Faction, "Buildings").Single(r => r[1] == "Shadow Spire");
            return (float)Num(Must(new Regex(@"detector (?<n>\d+(?:\.\d+)?) m", Opts), row[^2], "Spire detector").Groups["n"].Value);
        }
    }

    // ---------- scenes ----------

    /// <summary>A flat sim on <paramref name="d"/>: player 0 the Shadow, player 1 <paramref name="opponent"/>, both human seats.</summary>
    private static Simulation Scene(GameData d, string opponent = "malazan", bool combat = true, int size = 48, int units = 128)
    {
        var seats = ImmutableArray.Create(
            new PlayerSeat(d.FindFaction(Faction), SeatController.Human, AiDifficulty.Normal),
            new PlayerSeat(d.FindFaction(opponent), SeatController.Human, AiDifficulty.Normal));
        return new Simulation(new SimConfig(1, 2, units, 8 * units + 32) { Data = d, Combat = combat, Seats = seats }, LocalMovementTests.Flat(size));
    }

    private static EntityHandle Place(Simulation sim, int owner, string type, Vector2 at)
    {
        int t = sim.World.Data.FindUnit(type);
        Assert.True(t >= 0, $"the data has no unit '{type}'");
        return CombatScenes.Place(sim, owner, t, at);
    }

    private static Vector2 At(Simulation sim, int x, int y, float dx = 0f, float dy = 0f) => CombatScenes.At(sim, x, y, dx, dy);

    /// <summary>A target that never answers: player 1's Malazan Laborer with a million hit points.</summary>
    private static EntityHandle Dummy(Simulation sim, Vector2 at)
    {
        EntityHandle h = Place(sim, 1, "malazan_laborer", at);
        sim.World.Units.Hp[h.Index] = 1_000_000;
        return h;
    }

    private static int Expected(GameData d, string attacker, EntityHandle victim, World w, double factor)
    {
        UnitDef v = d.Units[w.Units.TypeId[victim.Index]];
        return DamageCalc.Compute(d.DamageTable, d.Units[d.FindUnit(attacker)].Attack, 0, v.ArmorClass, v.Armor, (float)factor);
    }

    // ---------- forest stealth ----------

    /// <summary>
    /// <paramref name="type"/> beside a tree, never hit, is Stealthed at once; it strikes a dummy, the dummy is taken away, and it
    /// is Stealthed again exactly the page's delay after its blow landed (the 3 s Revealed of <c>rules.json</c> is not longer).
    /// </summary>
    internal static void ForestRow(GameData d, string type)
    {
        int delay = ForestDelayTicks;
        Assert.True(d.Rules.RevealTicks <= delay, "Revealed outlasts the page's delay: the row would measure Revealed");
        Simulation sim = Scene(d);
        World w = sim.World;
        UnitStore u = w.Units;
        ForestScenes.Tree(sim, 20, 20);
        EntityHandle h = Place(sim, 0, type, At(sim, 21, 20));
        EntityHandle victim = Dummy(sim, At(sim, 21, 20, dx: 1.2f));
        sim.Enqueue(Command.HoldPosition(0, h));
        sim.Tick();
        Assert.True(w.IsStealthed(h.Index), $"{type} beside a tree, never hit, is not Stealthed");
        int full = u.Hp[victim.Index];
        sim.Enqueue(Command.Attack(0, h, victim, false));
        CombatScenes.RunUntil(sim, () => u.Hp[victim.Index] < full, 200);
        Assert.True(u.Hp[victim.Index] < full, $"{type} never struck");
        int landed = sim.TickNumber - 1;
        Assert.False(w.IsStealthed(h.Index));
        u.Free(victim);
        int back = -1;
        for (int t = 0; t < delay * 3 && back < 0; t++)
        {
            sim.Tick();
            if (w.IsStealthed(h.Index)) back = sim.TickNumber - 1;
        }
        Assert.True(back >= 0, $"{type} never hid again");
        Assert.Equal(delay, back - landed);
    }

    [Theory]
    [InlineData(Thrall)]
    [InlineData(Warrior)]
    [InlineData(Stalker)]
    public void ANonSiegeUnitBesideATree_IsStealthedThePagesDelayAfterItsLastBlow(string type) => ForestRow(TestSim.Data, type);

    /// <summary>The page's excepted slot (the Edur Ram) never hides beside the tree a Thrall hides beside.</summary>
    internal static void RamRow(GameData d)
    {
        Assert.Contains("siege", ForestExcept);
        Assert.Equal(UnitSlot.Siege, d.Units[d.FindUnit(Ram)].Slot);
        Simulation sim = Scene(d);
        World w = sim.World;
        ForestScenes.Tree(sim, 20, 20);
        EntityHandle ram = Place(sim, 0, Ram, At(sim, 21, 20));
        EntityHandle thrall = Place(sim, 0, Thrall, At(sim, 19, 20));
        sim.Enqueue(Command.HoldPosition(0, ram));
        sim.Enqueue(Command.HoldPosition(0, thrall));
        for (int t = 0; t < ForestDelayTicks * 3; t++)
        {
            sim.Tick();
            Assert.False(w.IsStealthed(ram.Index), $"the Edur Ram is Stealthed at tick {sim.TickNumber - 1}");
        }
        Assert.True(w.IsStealthed(thrall.Index), "the Thrall beside the same tree is not Stealthed");
    }

    [Fact]
    public void TheEdurRam_IsNeverStealthed_BesideTheTreeAThrallHidesBeside() => RamRow(TestSim.Data);

    /// <summary>A Thrall chopping a tree with an Edur Longhall to carry to stays hidden every tick it chops (gathering is not attacking).</summary>
    [Fact]
    public void AThrallChopping_StaysHidden_EveryTickItChops()
    {
        GameData d = TestSim.Data;
        Simulation sim = Scene(d, combat: false);
        World w = sim.World;
        UnitStore u = w.Units;
        ForestScenes.Tree(sim, 20, 20);
        Assert.True(w.Buildings.Spawn(0, d.FindBuilding("shadow_longhall"), 18 * w.NavGrid.Width + 26, out _));
        EntityHandle h = Place(sim, 0, Thrall, At(sim, 21, 20));
        sim.Enqueue(Command.Gather(0, h, At(sim, 20, 20)));
        int chopping = 0;
        for (int t = 0; t < 1200; t++)
        {
            sim.Tick();
            if (u.State[h.Index] != UnitState.Gathering || !ForestScenes.WasBesideTree(sim, h)) continue;
            chopping++;
            Assert.True(w.IsStealthed(h.Index), $"the Thrall chops unhidden at tick {sim.TickNumber - 1}");
        }
        Assert.True(chopping > 100, $"the Thrall chopped only {chopping} ticks");
        Assert.True(w.Wood[0] > 0, "no wood came home: the Thrall never finished a trip");
    }

    // ---------- Shadowed: the Archer's stand-still stealth and first shot ----------

    /// <summary>
    /// The Archer in the open (no tree on the map) is Stealthed exactly the page's delay after its position last changed; a
    /// move ends it, and it hides again the delay after it comes to rest.
    /// </summary>
    internal static void StillRow(GameData d)
    {
        int delay = StillDelayTicks;
        Simulation sim = Scene(d, combat: false);
        World w = sim.World;
        UnitStore u = w.Units;
        EntityHandle a = Place(sim, 0, Archer, At(sim, 10, 10));
        int lastChange = 0, hidden = -1; // a placed unit is first seen by tick 0's pass
        Vector2 last = u.Position[a.Index];
        void Run(int ticks, bool stopWhenHidden)
        {
            for (int t = 0; t < ticks; t++)
            {
                sim.Tick();
                int now = sim.TickNumber - 1;
                if (u.Position[a.Index] != last) (last, lastChange) = (u.Position[a.Index], now);
                if (w.IsStealthed(a.Index) && hidden < 0) hidden = now;
                if (stopWhenHidden && hidden >= 0) return;
            }
        }
        Run(delay * 3, stopWhenHidden: true);
        Assert.Equal(lastChange + delay, hidden);
        sim.Enqueue(Command.Move(0, a, At(sim, 16, 10)));
        hidden = -1;
        bool revealedByMove = false;
        for (int t = 0; t < 600 && !revealedByMove; t++)
        {
            sim.Tick();
            if (u.Position[a.Index] != last) (last, lastChange) = (u.Position[a.Index], sim.TickNumber - 1);
            revealedByMove = !w.IsStealthed(a.Index);
        }
        Assert.True(revealedByMove, "the move never ended the stand-still stealth");
        Run(1200, stopWhenHidden: true);
        Assert.True(hidden >= 0, "never hid again after the move");
        Assert.Equal(lastChange + delay, hidden);
    }

    [Fact]
    public void TheShadowArcher_InTheOpen_IsStealthedThePagesDelayAfterItStops_AndAMoveEndsIt() => StillRow(TestSim.Data);

    /// <summary>The Archer hidden by standing still: its first arrow deals x (1 + the page's bonus), its second x 1.</summary>
    internal static void FirstShotRow(GameData d)
    {
        Simulation sim = Scene(d);
        World w = sim.World;
        EntityHandle a = Place(sim, 0, Archer, At(sim, 10, 20));
        EntityHandle t = Dummy(sim, At(sim, 40, 40)); // out of sight while the Archer waits
        sim.Enqueue(Command.HoldPosition(0, a));
        for (int k = 0; k <= StillDelayTicks; k++) sim.Tick();
        Assert.True(w.IsStealthed(a.Index), "the Archer is not hidden before its first shot");
        w.Units.Position[t.Index] = At(sim, 15, 20); // 10 m: inside its range
        sim.Enqueue(Command.Attack(0, a, t, false));
        int[] hits = HitBonusScenes.FirstHits(sim, t, 2).Select(h => h.Damage).ToArray();
        Assert.Equal(new[] { Expected(d, Archer, t, w, 1 + FirstShotBonus), Expected(d, Archer, t, w, 1) }, hits);
    }

    [Fact]
    public void TheShadowArchersFirstShotFromHiding_DealsThePagesBonus_ItsSecondDoesNot() => FirstShotRow(TestSim.Data);

    // ---------- Pack Hunter ----------

    /// <summary>A Hound's first blow with <paramref name="mates"/> other own Hounds within the page's reach: x (1 + step x min(mates, cap)).</summary>
    internal static void PackRow(GameData d, int mates)
    {
        (double step, double reach, int cap) = Pack;
        Simulation sim = Scene(d);
        World w = sim.World;
        Vector2 p = At(sim, 20, 20);
        EntityHandle h = Place(sim, 0, Hound, p);
        EntityHandle t = Dummy(sim, p + new Vector2(1.2f, 0f));
        // The mates hold, out of the dummy's reach, every one within the page's reach of the striker.
        Vector2[] spots = { new(-2f, 0f), new(0f, 2.5f), new(0f, -2.5f), new(-4.5f, 0f), new(0f, 5f) };
        for (int k = 0; k < mates; k++)
        {
            Assert.True(spots[k].Length() <= reach);
            EntityHandle m = Place(sim, 0, Hound, p + spots[k]);
            sim.Enqueue(Command.HoldPosition(0, m));
        }
        sim.Enqueue(Command.Attack(0, h, t, false));
        int first = HitBonusScenes.FirstHits(sim, t, 1)[0].Damage;
        Assert.Equal(Expected(d, Hound, t, w, 1 + step * Math.Min(mates, cap)), first);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void AHoundsBlow_WithOtherHoundsNear_GainsThePagesStepPerHound_UpToItsCap(int mates) => PackRow(TestSim.Data, mates);

    // ---------- the Hound limit ----------

    /// <summary>
    /// A Shadow base with Age II, two Shadow Kennels and room for every Hound: with one fewer than the page's limit alive or
    /// queued a Train is accepted; at the limit (alive plus queued) the next is refused with LimitReached and nothing is paid.
    /// </summary>
    internal static void LimitRow(GameData d)
    {
        int limit = Limit;
        Simulation sim = Scene(d, combat: false);
        World w = sim.World;
        int hound = d.FindUnit(Hound), kennels = d.FindBuilding("shadow_kennels"), house = d.FindBuilding("shadow_hearth_house");
        w.Techs.Set(0, d.FindTech("age_ii"), true);
        int gw = w.NavGrid.Width;
        Assert.True(w.Buildings.Spawn(0, d.FindBuilding("shadow_longhall"), 30 * gw + 30, out _));
        Assert.True(w.Buildings.Spawn(0, kennels, 4 * gw + 4, out EntityHandle k1));
        Assert.True(w.Buildings.Spawn(0, kennels, 4 * gw + 14, out EntityHandle k2));
        for (int i = 0; i < 6; i++) Assert.True(w.Buildings.Spawn(0, house, 12 * gw + 4 + 3 * i, out _));
        BuildMaps.SetTotals(sim, 0, 20_000, 20_000);
        List<TrainError> refused = UnitLimitTests.Refusals(sim);
        UnitLimitTests.PlaceLive(sim, 0, hound, limit - 2);
        sim.Enqueue(Command.Train(0, ProductionMaps.In(sim, k1.Index), hound));
        UnitLimitTests.Apply(sim);
        Assert.Equal(limit - 1, UnitLimitTests.Count(w, 0, hound));
        Assert.True(w.CanTrain(0, k2.Index, hound, out TrainError why), $"one under the page's limit, a Hound is refused: {why}");
        sim.Enqueue(Command.Train(0, ProductionMaps.In(sim, k2.Index), hound)); // the limit-th: accepted
        UnitLimitTests.Apply(sim);
        Assert.Empty(refused);
        Assert.Equal(limit, UnitLimitTests.Count(w, 0, hound));
        int gold = w.Gold[0], wood = w.Wood[0];
        Assert.False(w.CanTrain(0, k1.Index, hound, out why));
        Assert.Equal(TrainError.LimitReached, why);
        sim.Enqueue(Command.Train(0, ProductionMaps.In(sim, k1.Index), hound)); // one more: refused
        UnitLimitTests.Apply(sim);
        Assert.Equal(new[] { TrainError.LimitReached }, refused);
        Assert.Equal((gold, wood), (w.Gold[0], w.Wood[0]));
        Assert.Equal(limit, UnitLimitTests.Count(w, 0, hound));
    }

    [Fact]
    public void TheHoundOverThePagesLimit_AliveAndQueued_IsRefusedWithLimitReached_NothingPaid() => LimitRow(TestSim.Data);

    // ---------- Shadow-step ----------

    /// <summary>
    /// A K'risnan Sorcerer with an Edur Warrior, a Shadow Archer, a Thrall and an Edur Ram round it inside the page's radius and
    /// a second Warrior outside it casts Shadow-step at a point the page's range away: the caster and every one inside the radius
    /// whose slot the page does not except land at the point plus their offsets; the Ram and the far Warrior stay.
    /// </summary>
    internal static void StepRow(GameData d)
    {
        (float range, float radius, string[] except) = Step;
        Simulation sim = TestSim.Explored(Scene(d, combat: false));
        World w = sim.World;
        UnitStore u = w.Units;
        Vector2 home = At(sim, 12, 24);
        EntityHandle caster = Place(sim, 0, Sorcerer, home);
        (string Type, Vector2 Offset)[] group =
        {
            (Warrior, new(2f, 0f)), (Archer, new(0f, 2f)), (Thrall, new(0f, -2f)), (Ram, new(-2.5f, 0f)), (Warrior, new(radius + 2f, 0f)),
        };
        var placed = group.Select(g => Place(sim, 0, g.Type, home + g.Offset)).ToArray();
        int step = d.Units[d.FindUnit(Sorcerer)].Abilities.IndexOf(d.FindAbility(ShadowStepPagePinTests.ShippedId));
        Assert.True(step >= 0, "the K'risnan Sorcerer has no Shadow-step");
        sim.Tick();
        Vector2[] before = placed.Select(h => u.Position[h.Index]).ToArray();
        Vector2 casterAt = u.Position[caster.Index];
        Vector2 point = casterAt + new Vector2(range, 0f);
        sim.Enqueue(Command.UseAbility(0, caster, step, point));
        AbilityScenes.TickOf(sim, caster, resolved: true);
        Assert.True(Vector2.Distance(point, u.Position[caster.Index]) < 1e-3f, $"the caster stands at {u.Position[caster.Index]}, not {point}");
        for (int k = 0; k < placed.Length; k++)
        {
            Vector2 offset = before[k] - casterAt;
            string slot = DataLimits.SlotIds[(int)d.Units[d.FindUnit(group[k].Type)].Slot];
            bool goes = offset.Length() <= radius && !except.Contains(slot);
            Vector2 want = goes ? point + offset : before[k];
            Assert.True(Vector2.Distance(want, u.Position[placed[k].Index]) < 1e-3f,
                $"{group[k].Type} at offset {offset}: {(goes ? "should land at" : "should stay at")} {want}, stands at {u.Position[placed[k].Index]}");
        }
    }

    [Fact]
    public void ShadowStep_CarriesTheCasterAndOwnUnitsInThePagesRadius_ToItsRange_WithTheirFormation_LeavingTheRam() => StepRow(TestSim.Data);

    // ---------- Summon Wraiths ----------

    private static List<EntityHandle> Wraiths(World w) => SummonTests.Summoned(w).Where(h => w.Units.TypeId[h.Index] == w.Data.FindUnit(Wraith)).ToList();

    /// <summary>
    /// Refused before the page's tech (nothing spent, no cooldown); after it the page's count of Wraiths, free, of no
    /// population, never trainable, never hidden though one stands beside a tree, gone the page's lifetime after the resolve.
    /// </summary>
    internal static void SummonRow(GameData d)
    {
        (int count, int lifetime, string techKey) = Summon;
        Simulation sim = TestSim.Explored(Scene(d, combat: false));
        World w = sim.World;
        UnitStore u = w.Units;
        int gw = w.NavGrid.Width;
        Assert.True(w.Buildings.Spawn(0, d.FindBuilding("shadow_longhall"), 30 * gw + 30, out EntityHandle hall));
        ForestScenes.Tree(sim, 21, 21);
        EntityHandle caster = Place(sim, 0, Sorcerer, At(sim, 20, 20));
        int ability = d.FindAbility(ShadowSummonPage.SummonId);
        int index = d.Units[d.FindUnit(Sorcerer)].Abilities.IndexOf(ability);
        Assert.True(index >= 0, "the K'risnan Sorcerer has no Summon Wraiths");
        int ready = caster.Index * DataLimits.MaxUnitAbilities + index;
        sim.Tick();

        // Before the tech: turned down, nothing spent.
        int gold = w.Gold[0], wood = w.Wood[0], halfPop = w.HalfPop[0];
        Assert.False(w.IsAbilityUnlocked(0, ability), "Summon Wraiths is unlocked before Wraith-binding");
        sim.Enqueue(Command.UseAbility(0, caster, index, u.Position[caster.Index]));
        for (int t = 0; t < 60; t++) sim.Tick();
        Assert.Empty(Wraiths(w));
        Assert.Equal(0, u.AbilityReadyTick[ready]);
        Assert.NotEqual(UnitState.Casting, u.State[caster.Index]);
        Assert.Equal((gold, wood, halfPop), (w.Gold[0], w.Wood[0], w.HalfPop[0]));

        // After it.
        w.Techs.Set(0, d.FindTech(techKey), true);
        Assert.True(w.IsAbilityUnlocked(0, ability));
        sim.Enqueue(Command.UseAbility(0, caster, index, u.Position[caster.Index]));
        int resolve = AbilityScenes.TickOf(sim, caster, resolved: true);
        List<EntityHandle> wraiths = Wraiths(w);
        Assert.Equal(count, wraiths.Count);
        Assert.Equal((gold, wood, halfPop), (w.Gold[0], w.Wood[0], w.HalfPop[0]));
        Assert.Contains(wraiths, h => ForestStealthSystem.BesideTree(w, u.Position[h.Index]));
        int wraithType = d.FindUnit(Wraith);
        Assert.False(w.CanTrain(0, hall.Index, wraithType, out _), "the Edur Longhall can train a Wraith");
        for (int b = 0; b < d.Buildings.Length; b++) Assert.DoesNotContain(wraithType, d.UnitsTrainedAt(b));
        foreach (EntityHandle h in wraiths) Assert.Equal(resolve + lifetime, u.ExpiresAtTick[h.Index]);
        while (sim.TickNumber <= resolve + lifetime - 1)
        {
            sim.Tick();
            foreach (EntityHandle h in wraiths)
                if (u.IsAlive(h)) Assert.False(w.IsStealthed(h.Index), $"a Wraith is Stealthed at tick {sim.TickNumber - 1}");
            if (sim.TickNumber - 1 < resolve + lifetime - 1) Assert.All(wraiths, h => Assert.True(u.IsAlive(h), $"a Wraith is gone at tick {sim.TickNumber - 1}, before {resolve + lifetime}"));
        }
        for (int t = 0; t < 2; t++) sim.Tick();
        Assert.All(wraiths, h => Assert.False(u.IsAlive(h), $"a Wraith outlives the page's {lifetime / Tps} s"));
    }

    [Fact]
    public void SummonWraiths_RefusedBeforeWraithBinding_ThenThePagesFreeWraiths_GoneAfterThePagesLifetime() => SummonRow(TestSim.Data);

    /// <summary>A Wraith summoned after Armor I and II has the page's armor plus docs/02's +2: an Edur Warrior's blow on it says so.</summary>
    [Fact]
    public void AWraithSummonedAfterTheTwoArmorUpgrades_HasThePagesArmorPlusTwo()
    {
        GameData d = TestSim.Data;
        (_, _, string techKey) = Summon;
        Simulation sim = TestSim.Explored(Scene(d, opponent: Faction));
        World w = sim.World;
        UnitStore u = w.Units;
        foreach (string t in new[] { techKey, "armor_1", "armor_2" }) w.Techs.Set(0, d.FindTech(t), true);
        EntityHandle caster = Place(sim, 0, Sorcerer, At(sim, 10, 10));
        int index = d.Units[d.FindUnit(Sorcerer)].Abilities.IndexOf(d.FindAbility(ShadowSummonPage.SummonId));
        sim.Enqueue(Command.UseAbility(0, caster, index, u.Position[caster.Index]));
        AbilityScenes.TickOf(sim, caster, resolved: true);
        EntityHandle wraith = Wraiths(w)[0];
        int wraithType = d.FindUnit(Wraith);
        Assert.Equal(WraithArmorUpgraded, d.Units[wraithType].Armor + DamageCalc.Points(w.Techs.Bonus(0, wraithType, TechStat.Armor)));
        // The blow: an enemy Edur Warrior (player 1, no upgrades) strikes it once.
        u.Hp[wraith.Index] = 1_000;
        u.Hold[wraith.Index] = true;
        EntityHandle foe = Place(sim, 1, Warrior, u.Position[wraith.Index] + new Vector2(0.9f, 0f));
        sim.Enqueue(Command.Attack(1, foe, wraith, false));
        int hit = HitBonusScenes.FirstHits(sim, wraith, 1)[0].Damage;
        UnitDef wd = d.Units[wraithType];
        Assert.Equal(DamageCalc.Compute(d.DamageTable, d.Units[d.FindUnit(Warrior)].Attack, 0, wd.ArmorClass, WraithArmorUpgraded), hit);
    }

    // ---------- the Shadow Spire ----------

    /// <summary>A Shadow Spire of player 0 and a hidden Thrall of player 1 (two Shadow seats) beside a tree 0.1 m inside or outside the page's detector radius.</summary>
    internal static void SpireRow(GameData d, float beyond)
    {
        float detector = SpireDetector;
        Simulation sim = Scene(d, opponent: Faction, combat: false, size: 64);
        World w = sim.World;
        EntityHandle spire = TowerTests.PlaceBuilding(sim, 0, d.FindBuilding("shadow_spire"), 30, 30);
        Vector2 centre = CombatSystem.BuildingCentre(w, spire.Index);
        Vector2 at = centre - new Vector2(detector + beyond, 0f);
        Assert.True(w.NavGrid.WorldToCell(at, out int cx, out int cy));
        ForestScenes.Tree(sim, cx, cy - 1);
        EntityHandle h = Place(sim, 1, Thrall, at);
        for (int t = 0; t < 2; t++) sim.Tick();
        Assert.True(w.IsStealthed(h.Index), "the Thrall beside the tree is not hidden");
        Assert.Equal(beyond < 0, w.IsDetectedBy(0, h.Index));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(0.1f)]
    public void TheShadowSpire_DetectsAHiddenUnitInsideThePagesRadius_NotBeyond(float beyond) => SpireRow(TestSim.Data, beyond);

    // ---------- the mutants ----------

    /// <summary>A copy of the shipped data with one of the Shadow's numbers changed, and the row it must turn red.</summary>
    private static readonly Dictionary<string, (Action<TestDataDir> Edit, Action<GameData> Row)> s_mutants = new()
    {
        ["forest delay 4"] = (dir => dir.EditJson("factions/shadow/faction.json", r => r["forestStealth"]!["delay"] = 4), d => ForestRow(d, Warrior)),
        ["forest exceptSlots empty"] = (dir => dir.EditJson("factions/shadow/faction.json", r => r["forestStealth"]!["exceptSlots"] = new JsonArray()), RamRow),
        ["still delay 4"] = (dir => dir.SetUnitField(Faction, Archer, "stillStealth.delay", "4"), StillRow),
        ["first-shot bonus 0.4"] = (dir => dir.SetUnitField(Faction, Archer, "attack.fromStealthBonus", "0.4"), FirstShotRow),
        ["pack step 0.2"] = (dir => dir.EditJson("factions/shadow/units.json", r => Row(r, Hound)["passives"]![0]!["damageBonus"] = 0.2), d => PackRow(d, 1)),
        ["limit 6"] = (dir => dir.SetUnitField(Faction, Hound, "maxAlive", "6"), LimitRow),
        ["teleport exceptSlots empty"] = (dir => dir.EditJson("factions/shadow/abilities.json", r => Ability(r, ShadowStepPagePinTests.ShippedId)["effects"]![0]!.AsObject().Remove("exceptSlots")), StepRow),
        ["summon requires removed"] = (dir => dir.EditJson("factions/shadow/abilities.json", r => Ability(r, ShadowSummonPage.SummonId).Remove("requires")), SummonRow),
        ["spawn count 2"] = (dir => dir.EditJson("factions/shadow/abilities.json", r => Ability(r, ShadowSummonPage.SummonId)["effects"]![0]!["count"] = 2), SummonRow),
        ["spire detector 12"] = (dir => dir.EditJson("factions/shadow/buildings.json", r => r["buildings"]!.AsArray().Single(b => (string)b!["id"]! == "shadow_spire")!["detector"] = 12), d => SpireRow(d, -0.1f)),
    };

    private static JsonObject Row(JsonNode root, string id) => root["units"]!.AsArray().Single(u => (string)u!["id"]! == id)!.AsObject();

    private static JsonObject Ability(JsonNode root, string id) => root["abilities"]!.AsArray().Single(a => (string)a!["id"]! == id)!.AsObject();

    public static TheoryData<string> Mutants()
    {
        var rows = new TheoryData<string>();
        foreach (string k in s_mutants.Keys.OrderBy(k => k, StringComparer.Ordinal)) rows.Add(k);
        return rows;
    }

    /// <summary>Each mechanic's row goes red on a copy of the files with its number changed (the copy loads; only the row fails).</summary>
    [Theory]
    [MemberData(nameof(Mutants))]
    public void EachRow_GoesRed_OnACopyWithItsNumberChanged(string mutant)
    {
        (Action<TestDataDir> edit, Action<GameData> row) = s_mutants[mutant];
        GameData d = AiScenes.DataWith(edit);
        Exception e = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => row(d));
        output.WriteLine($"{mutant}: {e.Message}");
    }
}
