using System.Text.Json.Nodes;
using Rts.Sim.Data;
using Rts.Sim.Tests.Content;

namespace Rts.Sim.Tests.QA.Content;

/// <summary>
/// QA (D2, session 2026-10-06-2114): the fourteen-unit rosters checked against QA's own table (typed from the
/// faction pages' "Units" tables and unit notes, keyed by id, times already in ticks so the loader's conversion is
/// checked independently), plus where each unit can be trained, and mutation probes showing the loader's validation
/// and the content hash reach every entry, not just index 0.
/// </summary>
public class UnitRosterQaTests
{
    // Page "melee" range, docs/02 "Units" note and docs/03 "Data format": 0.5 m edge to edge.
    private const float M = 0.5f;

    // id, faction, slot, name, hp, armor, armor class, attack, damage type, cooldown ticks, range, min range,
    // speed m/s, sight, gold, wood, pop, train ticks, trained at, splash, friendly fire, bonus vs (from unit notes)
    private static readonly (string Id, string Faction, UnitSlot Slot, string Name, int Hp, int Armor, string Class, int Atk, string Type, int CdTicks, float Range, float Min, double Speed, int Sight, int Gold, int Wood, int Pop, int TrainTicks, string At, float Splash, bool Ff, string Bonus)[] Expected =
    {
        ("malazan_laborer", "malazan", UnitSlot.Worker, "Laborer", 40, 0, "light", 4, "melee", 30, M, 0, 4.0, 14, 50, 0, 1, 240, "malazan_garrison_keep", 0, false, ""),
        ("malazan_heavy_infantry", "malazan", UnitSlot.Line, "Heavy Infantry", 130, 3, "heavy", 10, "melee", 30, M, 0, 3.0, 14, 54, 20, 1, 280, "malazan_barracks", 0, false, "mounted=1.5"),
        ("malazan_crossbowman", "malazan", UnitSlot.Ranged, "Crossbowman", 55, 0, "light", 9, "pierce", 44, 15, 0, 3.2, 18, 36, 45, 1, 320, "malazan_crossbow_range", 0, false, "heavy=1.3"),
        ("malazan_wickan_lancer", "malazan", UnitSlot.Shock, "Wickan Lancer", 150, 1, "mounted", 12, "melee", 36, M, 0, 6.2, 16, 90, 30, 2, 520, "malazan_wickan_corral", 0, false, "light=1.5"),
        ("malazan_cadre_mage", "malazan", UnitSlot.Caster, "Cadre Mage", 60, 0, "light", 9, "magic", 44, 12, 0, 3.2, 16, 100, 50, 2, 600, "malazan_cadre_tower", 1.5f, false, ""),
        ("malazan_catapult", "malazan", UnitSlot.Siege, "Catapult", 220, 4, "heavy", 50, "siege", 100, 24, 6, 2.2, 18, 200, 150, 3, 800, "malazan_engineers_yard", 2.5f, true, ""),
        ("malazan_sapper", "malazan", UnitSlot.Unique, "Sapper", 70, 1, "light", 20, "siege", 60, 8, 0, 3.4, 16, 72, 40, 1, 400, "malazan_engineers_yard", 2.0f, true, ""),
        ("whirlwind_camp_follower", "whirlwind", UnitSlot.Worker, "Camp Follower", 36, 0, "light", 4, "melee", 30, M, 0, 4.0, 14, 40, 0, 1, 240, "whirlwind_holy_camp", 0, false, ""),
        ("whirlwind_raider", "whirlwind", UnitSlot.Line, "Raider", 108, 1, "heavy", 11, "melee", 30, M, 0, 3.4, 14, 48, 16, 1, 360, "whirlwind_raider_camp", 0, false, "heavy=1.2,mounted=1.5"),
        ("whirlwind_desert_archer", "whirlwind", UnitSlot.Ranged, "Desert Archer", 50, 0, "light", 7, "pierce", 36, 14, 0, 3.6, 18, 32, 36, 1, 400, "whirlwind_archer_camp", 0, false, ""),
        ("whirlwind_horse_raider", "whirlwind", UnitSlot.Shock, "Horse Raider", 135, 0, "mounted", 11, "melee", 32, M, 0, 6.6, 18, 72, 24, 2, 520, "whirlwind_horse_lines", 0, false, "light=1.5"),
        ("whirlwind_priest", "whirlwind", UnitSlot.Caster, "Priest of the Whirlwind", 54, 0, "light", 9, "magic", 44, 12, 0, 3.2, 16, 80, 40, 2, 600, "whirlwind_shrine", 1.5f, false, ""),
        ("whirlwind_battering_ram", "whirlwind", UnitSlot.Siege, "Battering Ram", 240, 6, "heavy", 60, "siege", 60, M, 0, 2.4, 10, 160, 120, 3, 720, "whirlwind_ram_yard", 0, false, ""),
        ("whirlwind_zealot", "whirlwind", UnitSlot.Unique, "Zealot", 63, 0, "light", 9, "melee", 20, M, 0, 4.4, 14, 30, 10, 1, 200, "whirlwind_raider_camp", 0, false, ""),
        // D28: teblor.md "Units" and "Unit notes" (Warrior x1.5 vs Mounted, Destrier Rider x1.5 vs Light, Shaman splash 1.5 m).
        // The War-dog's gold and train ticks are the pack item's (one queue item, three dogs), its pop each dog's.
        ("teblor_gatherer", "teblor", UnitSlot.Worker, "Gatherer", 70, 0, "light", 6, "melee", 30, M, 0, 4.0, 14, 75, 0, 1, 320, "teblor_longhouse", 0, false, ""),
        ("teblor_warrior", "teblor", UnitSlot.Line, "Warrior", 320, 2, "giant", 22, "melee", 36, M, 0, 3.4, 16, 120, 30, 2, 560, "teblor_war_lodge", 0, false, "mounted=1.5"),
        ("teblor_javelin_thrower", "teblor", UnitSlot.Ranged, "Javelin Thrower", 140, 1, "giant", 12, "pierce", 52, 11, 0, 3.4, 18, 70, 50, 2, 520, "teblor_javelin_ground", 0, false, ""),
        ("teblor_destrier_rider", "teblor", UnitSlot.Shock, "Destrier Rider", 360, 2, "mounted", 24, "melee", 40, M, 0, 5.6, 16, 160, 60, 3, 720, "teblor_stables", 0, false, "light=1.5"),
        ("teblor_shaman", "teblor", UnitSlot.Caster, "Shaman", 130, 0, "giant", 10, "magic", 48, 10, 0, 3.4, 16, 130, 60, 2, 720, "teblor_shamans_circle", 1.5f, false, ""),
        ("teblor_breaker", "teblor", UnitSlot.Siege, "Breaker", 380, 3, "giant", 40, "siege", 60, M, 0, 3.0, 14, 180, 120, 3, 900, "teblor_breakers_hall", 0, false, ""),
        ("teblor_war_dog", "teblor", UnitSlot.Unique, "War-dog", 70, 0, "mounted", 7, "melee", 20, M, 0, 6.4, 16, 120, 0, 1, 480, "teblor_stables", 0, false, ""),
        // D44: shadow.md "Units", "Unit notes" (Edur Warrior x1.5 vs Mounted, Aptorian Stalker x1.5 vs Light, K'risnan Sorcerer
        // splash 1.5 m) and "Summoned unit" (the Wraith: no cost, pop, train time or hall).
        ("shadow_thrall", "shadow", UnitSlot.Worker, "Thrall", 40, 0, "light", 4, "melee", 30, M, 0, 4.0, 14, 50, 0, 1, 240, "shadow_longhall", 0, false, ""),
        ("shadow_edur_warrior", "shadow", UnitSlot.Line, "Edur Warrior", 115, 2, "heavy", 11, "melee", 30, M, 0, 3.4, 14, 60, 20, 1, 360, "shadow_warrior_lodge", 0, false, "mounted=1.5"),
        ("shadow_archer", "shadow", UnitSlot.Ranged, "Shadow Archer", 50, 0, "light", 9, "pierce", 40, 15, 0, 3.4, 18, 45, 50, 1, 440, "shadow_archers_shade", 0, false, ""),
        ("shadow_aptorian_stalker", "shadow", UnitSlot.Shock, "Aptorian Stalker", 140, 1, "mounted", 12, "melee", 32, M, 0, 6.4, 20, 95, 30, 2, 520, "shadow_kennels", 0, false, "light=1.5"),
        ("shadow_krisnan_sorcerer", "shadow", UnitSlot.Caster, "K'risnan Sorcerer", 60, 0, "light", 9, "magic", 44, 12, 0, 3.2, 16, 100, 60, 2, 600, "shadow_sanctum", 1.5f, false, ""),
        ("shadow_edur_ram", "shadow", UnitSlot.Siege, "Edur Ram", 220, 6, "heavy", 55, "siege", 60, M, 0, 2.6, 10, 150, 120, 3, 720, "shadow_ram_shed", 0, false, ""),
        ("shadow_hound", "shadow", UnitSlot.Unique, "Hound of Shadow", 220, 2, "mounted", 16, "melee", 28, M, 0, 6.8, 18, 150, 50, 3, 640, "shadow_kennels", 0, false, ""),
        ("shadow_wraith", "shadow", UnitDef.SummonedSlot, "Wraith", 40, 0, "light", 8, "magic", 30, M, 0, 4.5, 12, 0, 0, 0, 0, "", 0, false, ""),
    };

    // D28: the Teblor's M7 columns, typed from teblor.md "Units" (Scale, Spawn) and "Children of the Mountains" / "Unit
    // notes" (regen, Hamstring), checked independently of UnitContentTests: id, scale, spawn count, item half-pop.
    private static readonly (string Id, float Scale, int Spawn, int ItemHalfPop)[] TeblorM7 =
    {
        ("teblor_gatherer", 1.5f, 1, 2),
        ("teblor_warrior", 1.5f, 1, 4),
        ("teblor_javelin_thrower", 1.5f, 1, 4),
        ("teblor_destrier_rider", 1.5f, 1, 6),
        ("teblor_shaman", 1.5f, 1, 4),
        ("teblor_breaker", 1.5f, 1, 6),
        ("teblor_war_dog", 1f, 3, 6),
    };

    // Where each slot trains (docs/02 "Buildings" Provides); the unique's hall is stated on its faction page.
    private static readonly Dictionary<string, BuildingSlot> UniqueHall = new()
    {
        ["malazan_sapper"] = BuildingSlot.SiegeWorks,
        ["whirlwind_zealot"] = BuildingSlot.InfantryHall,
        ["teblor_war_dog"] = BuildingSlot.ShockHall,
        ["shadow_hound"] = BuildingSlot.ShockHall, // D43: shadow.md "Units", typed ahead of the roster
    };

    private static readonly Dictionary<UnitSlot, BuildingSlot> SlotHall = new()
    {
        [UnitSlot.Worker] = BuildingSlot.TownHall,
        [UnitSlot.Line] = BuildingSlot.InfantryHall,
        [UnitSlot.Ranged] = BuildingSlot.RangedHall,
        [UnitSlot.Shock] = BuildingSlot.ShockHall,
        [UnitSlot.Caster] = BuildingSlot.CasterHall,
        [UnitSlot.Siege] = BuildingSlot.SiegeWorks,
    };

    [Fact]
    public void EveryShippedUnit_MatchesQaTable_AndNothingElseShips()
    {
        GameData d = TestSim.Data;
        DamageTable t = d.DamageTable;
        Assert.Equal(Expected.Select(e => e.Id).OrderBy(s => s, StringComparer.Ordinal), d.Units.Select(u => u.Key).OrderBy(s => s, StringComparer.Ordinal));
        foreach (var e in Expected)
        {
            UnitDef u = d.Units[d.FindUnit(e.Id)];
            AttackDef a = u.Attack;
            Assert.Equal((e.Id, e.Faction, e.Slot, e.Name), (e.Id, d.Factions[u.Faction].Key, u.Slot, u.DisplayName));
            Assert.Equal((e.Id, e.Hp, e.Armor, e.Class), (e.Id, u.Hp, u.Armor, t.ArmorClassKeys[u.ArmorClass]));
            Assert.Equal((e.Id, e.Atk, e.Type, e.CdTicks), (e.Id, a.Value, t.DamageTypeKeys[a.DamageType], a.CooldownTicks));
            Assert.Equal((e.Id, e.Range, e.Min, e.Splash, e.Ff), (e.Id, a.Range, a.MinRange, a.Splash, a.FriendlyFire));
            Assert.Equal((e.Id, (float)(e.Speed / 20.0), (float)e.Sight), (e.Id, u.SpeedPerTick, u.Sight));
            Assert.Equal((e.Id, e.Gold, e.Wood, e.Pop * 2, e.TrainTicks, e.At), (e.Id, u.CostGold, u.CostWood, u.HalfPop, u.TrainTicks, u.TrainedAt));

            // Bonus multipliers: the notes' list, 1.0 against every other armor class.
            var bonus = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (string kv in e.Bonus.Split(',', StringSplitOptions.RemoveEmptyEntries))
                bonus[kv.Split('=')[0]] = float.Parse(kv.Split('=')[1], System.Globalization.CultureInfo.InvariantCulture);
            for (int ac = 0; ac < t.ArmorClassCount; ac++)
            {
                float want = bonus.TryGetValue(t.ArmorClassKeys[ac], out float b) ? b : 1f;
                Assert.True(want == a.BonusVs[ac], $"{e.Id} bonusVs {t.ArmorClassKeys[ac]}: want {want}, got {a.BonusVs[ac]}");
            }
        }
    }

    [Fact]
    public void UnitIds_AndNames_AreUnique_AndDisjointFromBuildingAndFactionIds()
    {
        GameData d = TestSim.Data;
        var other = new HashSet<string>(d.Buildings.Select(b => b.Key).Concat(d.Factions.Select(f => f.Key)), StringComparer.OrdinalIgnoreCase);
        Assert.All(d.Units, u => Assert.DoesNotContain(u.Key, other));
        Assert.Equal(d.Units.Length, d.Units.Select(u => u.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(d.Units.Length, d.Units.Select(u => u.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // A unit and a building sharing a player-facing name would be ambiguous in the HUD.
        var buildingNames = new HashSet<string>(d.Buildings.Select(b => b.DisplayName), StringComparer.OrdinalIgnoreCase);
        Assert.All(d.Units, u => Assert.DoesNotContain(u.DisplayName, buildingNames));
    }

    /// <summary>
    /// Every unit is buildable: it trains at an own-faction building of the slot that trains it. D43: a summoned-slot unit (the
    /// Wraith, docs/03 "For the data track (M8-6)") is trained nowhere, so it is left out here and checked as untrained.
    /// </summary>
    [Fact]
    public void EveryUnit_TrainsAtItsOwnFactionsHallForItsSlot()
    {
        GameData d = ContentScope.Data; // D43: the shipped data, or a ContentScope's copy
        foreach (UnitDef u in d.Units)
        {
            if (u.IsSummonedSlot)
            {
                Assert.True(u.TrainedAt.Length == 0 && u.TrainedAtTypeId < 0, $"{u.Key}: summoned, but trains at '{u.TrainedAt}'");
                continue;
            }
            int bi = d.FindBuilding(u.TrainedAt);
            Assert.True(bi >= 0, $"{u.Key}: trainedAt {u.TrainedAt} is not a building");
            BuildingDef b = d.Buildings[bi];
            // BUG-1210: a unique the table lacks fails by name, not with a bare KeyNotFoundException.
            BuildingSlot want = u.Slot == UnitSlot.Unique ? ContentFactions.Typed(UniqueHall, u.Key, "UnitRosterQaTests.UniqueHall") : SlotHall[u.Slot];
            Assert.Equal((u.Key, u.Faction, want), (u.Key, b.Faction, b.Slot));
        }
    }

    /// <summary>
    /// D28: the Teblor rows' M7 fields (scale, the War-dog pack, its Hamstring bite, the faction's regeneration), typed from
    /// teblor.md and read through the loader, so the seconds-to-ticks and HP/s-to-fixed-point conversions are checked too.
    /// </summary>
    [Fact]
    public void TheTeblorRoster_ScalePackHamstringAndRegen_MatchQaTable()
    {
        GameData d = TestSim.Data;
        foreach (var e in TeblorM7)
        {
            int i = d.FindUnit(e.Id);
            Assert.True(i >= 0, $"missing unit {e.Id}");
            UnitDef u = d.Units[i];
            Assert.Equal((e.Id, e.Scale, e.Spawn, e.ItemHalfPop), (e.Id, u.Scale, u.SpawnCount, u.ItemHalfPop));
        }
        // The pack's worth a dog: 120 / 0 over 3 is exactly 40 / 0 (docs/03 "Implementation (M7-3)").
        UnitDef dog = d.Units[d.FindUnit("teblor_war_dog")];
        Assert.Equal((40, 0), (dog.UnitCostGold, dog.UnitCostWood));
        // Hamstring: { onHit, slowed, 0.2, 2 s = 40 ticks }, the only passive any Teblor unit carries.
        Assert.True(dog.HitPassive >= 0, "teblor_war_dog has no onHit passive");
        UnitPassive bite = dog.Passives[dog.HitPassive];
        Assert.Equal(("slowed", 0.2f, 40), (d.Statuses[bite.Status].Key, bite.Magnitude, bite.DurationTicks));
        Assert.Single(dog.Passives);
        Assert.All(d.Units.Where(u => d.Factions[u.Faction].Key == "teblor" && u.Key != "teblor_war_dog"), u => Assert.Empty(u.Passives));
        // Regen 1 HP/s after 6 s: 20 fixed-point units a tick (400 a hit point), 120 ticks.
        FactionDef teblor = d.Factions[d.FindFaction("teblor")];
        Assert.Equal((20, 120), (teblor.RegenPerTick, teblor.RegenDelayTicks));
        Assert.All(d.Factions.Where(f => f.Key != "teblor"), f => Assert.Equal(0, f.RegenPerTick));
    }

    /// <summary>Within a faction a higher-tier unit never costs less than its line infantry (cost out of line with tier).</summary>
    [Fact]
    public void ShockCasterSiege_CostMoreThanLine_PerFaction()
    {
        GameData d = TestSim.Data;
        foreach (FactionDef f in d.Factions)
        {
            UnitDef[] us = d.Units.Where(u => u.Faction == f.Id).ToArray();
            int Total(UnitSlot s) { UnitDef u = us.Single(x => x.Slot == s); return u.CostGold + u.CostWood; }
            int line = Total(UnitSlot.Line);
            foreach (UnitSlot s in new[] { UnitSlot.Shock, UnitSlot.Caster, UnitSlot.Siege })
                Assert.True(Total(s) > line, $"{f.Key} {s} total {Total(s)} <= line {line}");
            Assert.True(Total(UnitSlot.Worker) < line, $"{f.Key} worker costs at least the line");
        }
    }

    public static IEnumerable<object[]> AllEntries()
    {
        // D-R37 (BUG-1186): every data faction and every entry of its file, not a typed pair of seven-entry files.
        GameData d = TestSim.Data;
        foreach (string f in ContentFactions.Keys)
        {
            int n = d.Units.Count(u => d.Factions[u.Faction].Key == f);
            for (int i = 0; i < n; i++) yield return new object[] { f, i };
        }
    }

    /// <summary>Mutation: one stat of any entry changed by 1 changes the content hash (the golden data-hash catches drift).</summary>
    [Theory]
    [MemberData(nameof(AllEntries))]
    public void OneStatOfAnyEntry_ChangesTheContentHash(string faction, int index)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson($"factions/{faction}/units.json", root =>
        {
            JsonObject u = root["units"]![index]!.AsObject();
            u["hp"] = (int)u["hp"]! + 1;
        });
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.NotEqual(TestSim.Data.ContentHash(), r.Data!.ContentHash());
    }

    /// <summary>Mutation: a description edit alone (a dropped period) changes the content hash too.</summary>
    [Fact]
    public void DescriptionEdit_ChangesTheContentHash()
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson("factions/whirlwind/units.json", root =>
        {
            JsonObject u = root["units"]![6]!.AsObject();
            u["description"] = ((string)u["description"]!).TrimEnd('.');
        });
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.NotEqual(TestSim.Data.ContentHash(), r.Data!.ContentHash());
    }

    /// <summary>Mutation: a bad value in the last entry is one error at that entry's path.</summary>
    [Theory]
    [InlineData("hp", "-1")]
    [InlineData("speed", "0")]
    [InlineData("slot", "\"hero\"")]
    [InlineData("armorClass", "\"structure_typo\"")]
    public void BadFieldInLastEntry_IsOneErrorAtItsIndex(string field, string raw)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson("factions/whirlwind/units.json", root => root["units"]![6]![field] = JsonNode.Parse(raw));
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.Null(r.Data);
        DataError e = Assert.Single(r.Errors);
        Assert.Equal("factions/whirlwind/units.json", e.File);
        Assert.StartsWith($"units[6].{field}", e.Path);
    }

    /// <summary>A Malazan unit id pasted into the Whirlwind file is a load error, not a silent override.</summary>
    [Fact]
    public void SameIdInBothFactionFiles_IsAnError()
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson("factions/whirlwind/units.json", root => root["units"]![3]!["id"] = "malazan_wickan_lancer");
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.Null(r.Data);
        Assert.NotEmpty(r.Errors);
    }

    /// <summary>
    /// Was the pinned gap "an unresolved <c>trainedAt</c> still loads"; flipped by M3-4 (sim track) as this pin asked:
    /// the loader resolves <c>trainedAt</c> now, so a cross-faction or misspelled one is one error at the unit's field.
    /// </summary>
    [Theory]
    [InlineData("malazan_barracks")]
    [InlineData("whirlwind_raider_camp_typo")]
    public void UnresolvedTrainedAt_IsOneErrorAtTheField(string trainedAt)
    {
        using TestDataDir dir = TestDataDir.CopyOfShipped();
        dir.EditJson("factions/whirlwind/units.json", root => root["units"]![1]!["trainedAt"] = trainedAt);
        DataLoadResult r = DataLoader.LoadAll(dir.Path);
        Assert.Null(r.Data);
        DataError e = Assert.Single(r.Errors);
        Assert.Equal(("factions/whirlwind/units.json", "units[1].trainedAt"), (e.File, e.Path));
    }
}
