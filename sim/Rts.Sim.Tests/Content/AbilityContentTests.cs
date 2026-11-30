using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Data;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// Content (D10a): every loaded ability's row in its faction page's "Abilities" table matches <c>abilities.json</c> cell by
/// cell, every page row is a loaded ability or a named allowance (abilities the sim hasn't shipped yet), and the loaded
/// statuses' names match docs/02 "Status effects" both ways. Columns are found by name, so a reordered table still pins.
/// </summary>
public class AbilityContentTests
{
    /// <summary>The data's factions, in data order (D-R36): a new faction's abilities are pinned the session they land.</summary>
    private static string[] Factions => ContentFactions.Keys;

    /// <summary>The "Abilities" header both pages share (docs/02 "Ability system" fields, Duration "—" when absent).</summary>
    public const string Header = "| Ability | Unit | Kind | Range | Radius | Cast | Cooldown | Duration | Effect |";

    /// <summary>
    /// Page rows that may have no <c>abilities.json</c> entry yet. Once one lands it is compared like any other, but its
    /// differences are reported, not failed, until it is removed here. The Cusser left the list in D10b (BUG-0350),
    /// Sandstorm in D10c; the next M4-4b-3 abilities go here when their page rows are written ahead of the sim.
    /// </summary>
    public static readonly string[] PendingAbilities = Array.Empty<string>();

    /// <summary>
    /// docs/02 "Status effects" rows the data track hasn't pinned yet (stealth, Regenerating), whether or not
    /// <c>statuses.json</c> has the entry: a landed one is compared like any other, but its differences, description
    /// numbers included, are reported, not failed, until it is removed here (Blinded left in D10c, Frenzied in D11,
    /// Stealthed and Revealed in D12).
    /// </summary>
    public static readonly string[] PendingStatuses = { "Regenerating" };

    /// <summary>D12: docs/02's Effect cell for a <c>stealthed</c> status (docs/02 "Stealth and detection" is the rule in full).</summary>
    public const string StealthedEffect = "Invisible and untargetable to enemies without detection";

    /// <summary>D12: docs/02's Effect cell for a <c>revealed</c> status.</summary>
    public const string RevealedEffect = "Cannot be stealthed (overrides Stealthed)";

    /// <summary>
    /// D12: the rule words a stealth status's (numberless) description must carry, so a rewording that drops the rule fails:
    /// Stealthed is unseen by enemies, untargetable, and beaten by detection; Revealed can't be stealthed.
    /// </summary>
    private static readonly (StatusKind Kind, string Claim, Regex Says)[] StealthClaims =
    {
        (StatusKind.Stealthed, "unseen by enemies", new Regex(@"\b(?:unseen|invisible)\b[^.]*\benem(?:y|ies)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (StatusKind.Stealthed, "untargetable", new Regex(@"\b(?:can't|cannot|can not) target\b|\buntargetable\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (StatusKind.Stealthed, "unless detected", new Regex(@"\bdetect(?:s|ed|ion|or)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (StatusKind.Revealed, "can't be stealthed", new Regex(@"\b(?:can't|cannot|can not) be stealthed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
    };

    /// <summary>
    /// D11: docs/02's Effect cell for a <c>frenzied</c> status, the kind's exact rule (docs/03 "Implementation (M4-4b-3a)":
    /// the swing's cooldown is <c>cooldown / (1 + m)</c> for the largest magnitude, the wind-up untouched).
    /// </summary>
    public const string FrenziedEffect = "Attacks faster: the attack cooldown is divided by 1 + the strength; the wind-up is unchanged; only the strongest counts";

    private const string StatusDoc = "docs/02-game-design.md";

    private readonly ITestOutputHelper _out;

    public AbilityContentTests(ITestOutputHelper output) => _out = output;

    private static GameData Data => TestSim.Data;

    /// <summary>The outcome of comparing a page to the data: <c>Problems</c> fail the pin, <c>Reports</c> are printed only.</summary>
    public sealed record Result(List<string> Problems, List<string> Reports);

    [Fact]
    public void BothPages_ShareTheAbilitiesHeader()
    {
        foreach (string faction in Factions)
        {
            (string[] header, _) = PageTables.NamedTable(PageTables.FactionLines(faction), "Abilities", faction + ".md");
            Assert.True(Header == "| " + string.Join(" | ", header) + " |",
                $"docs/factions/{faction}.md \"Abilities\" header is '| {string.Join(" | ", header)} |', expected '{Header}'");
        }
    }

    [Theory]
    [MemberData(nameof(ContentFactions.Theory), MemberType = typeof(ContentFactions))]
    public void EveryLoadedAbility_MatchesItsPageRow_AndEveryRowIsLoadedOrPending(string faction)
    {
        Result r = Compare(Data, Data.Abilities, faction, PageTables.FactionLines(faction));
        foreach (string line in r.Reports) _out.WriteLine(line);
        Assert.True(r.Problems.Count == 0, $"docs/factions/{faction}.md \"Abilities\" differs from abilities.json:\n" + string.Join("\n", r.Problems));
    }

    [Fact]
    public void TelasFire_IsLoaded_AndStrictlyPinned()
    {
        // Guards the pin itself: if Telas Fire stopped loading or became pending, every check above would pass vacuously.
        Assert.Contains(Data.Abilities, a => a.DisplayName == "Telas Fire");
        Assert.DoesNotContain("Telas Fire", PendingAbilities);
    }

    [Fact]
    public void PendingAbilities_AreRowsOnSomePage()
    {
        var rows = Factions.SelectMany(f => PageTables.NamedTable(PageTables.FactionLines(f), "Abilities", f + ".md").Rows)
            .Select(c => c[0]).ToHashSet(StringComparer.Ordinal);
        foreach (string name in PendingAbilities) Assert.True(rows.Contains(name), $"pending ability '{name}' has no faction-page row; drop it from the allowance");
    }

    /// <summary>
    /// The pin can fail (D10a criterion 1): one Telas Fire cell changed in memory gives a problem naming the ability and
    /// the column.
    /// </summary>
    [Theory]
    [InlineData("Ability", "| Telas Fire |", "| Telas Flame |")]
    [InlineData("Unit", "| Cadre Mage |", "| Cadre Adept |")]
    [InlineData("Kind", "| Target ground | 16 |", "| Target unit | 16 |")]
    [InlineData("Range", "| 16 |", "| 18 |")]
    [InlineData("Radius", "| 3 m |", "| 4 m |")]
    [InlineData("Radius", "| 3 m |", "| 3 |")]
    [InlineData("Radius", "| 3 m |", "| — |")] // BUG-1450: '—' is a spawn-only summon's Radius, not a target-ground ability's
    [InlineData("Cast", "| 0.8 s |", "| 1.0 s |")]
    [InlineData("Cooldown", "| 25 s |", "| 30 s |")]
    [InlineData("Duration", "| 25 s | — |", "| 25 s | 4 s |")]
    [InlineData("Effect", "Burning: 10 magic", "Burning: 12 magic")]
    [InlineData("Effect", "damage/s for 4 s", "damage/s for 5 s")]
    [InlineData("Effect", "Burning: 10 magic", "Burning: 10 fire")]
    [InlineData("Effect", "are Burning:", "are Slowed:")]
    [InlineData("Effect", "| Enemy units in the area", "| Own units in the area")]
    [InlineData("Effect", ". No effect on buildings", ". Full damage to buildings")]
    public void AMutatedTelasFireCell_FailsNamingAbilityAndColumn(string column, string cell, string mutant)
    {
        string[] lines = PageTables.FactionLines("malazan");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Telas Fire |", StringComparison.Ordinal));
        Assert.True(row >= 0 && lines[row].Contains(cell, StringComparison.Ordinal), $"malazan.md's Telas Fire row has no '{cell}'");
        lines[row] = lines[row].Replace(cell, mutant, StringComparison.Ordinal);

        Result r = Compare(Data, Data.Abilities, "malazan", lines);

        Assert.Contains(r.Problems, p => p.Contains("Telas Fire", StringComparison.Ordinal) && p.Contains(column, StringComparison.Ordinal));
    }

    /// <summary>
    /// BUG-1450: a summon's Radius cell on a teblor copy that gives the Shaman a summon "Call Spirits". With spawn effects only
    /// (the loader's shape: no radius) the page may write '—' or '0 m'; with a status effect too the summon has a radius
    /// (3 m, which the loader then requires), and '—' against it fails as it does on any other kind.
    /// </summary>
    [Theory]
    [InlineData(false, "—", null)]
    [InlineData(false, "0 m", null)]
    [InlineData(true, "3 m", null)]
    [InlineData(true, "—", "'Call Spirits' Radius: page '—', data 3 m")]
    public void ASummonsRadiusDash_IsAcceptedOnlyForSpawnEffectsOnly(bool withStatus, string radius, string? want)
    {
        GameData data = AiScenes.DataWith(dir =>
        {
            dir.EditJson("factions/teblor/abilities.json", root =>
            {
                var effects = new JsonArray(new JsonObject { ["kind"] = "spawn", ["unit"] = "teblor_war_dog", ["count"] = 3, ["lifetime"] = 20 });
                var a = new JsonObject
                {
                    ["id"] = "call_spirits", ["displayName"] = "Call Spirits", ["description"] = "Calls 3 beside the caster for 20 seconds.",
                    ["kind"] = "summon", ["castTime"] = 1.0, ["cooldown"] = 50, ["effects"] = effects,
                };
                if (withStatus)
                {
                    a["radius"] = 3;
                    a["affects"] = "enemy_units";
                    effects.Add(new JsonObject { ["kind"] = "applyStatus", ["status"] = "burning", ["magnitude"] = 10, ["duration"] = 4 });
                }
                root["abilities"]!.AsArray().Add(a);
            });
            dir.EditJson("factions/teblor/units.json", root =>
                root["units"]!.AsArray().Single(u => (string)u!["id"]! == "teblor_shaman")!["abilities"]!.AsArray().Add("call_spirits"));
        });
        List<string> lines = PageTables.FactionLines("teblor").ToList();
        int frenzy = lines.FindIndex(l => l.StartsWith("| Blood-oil Frenzy |", StringComparison.Ordinal));
        Assert.True(frenzy >= 0, "teblor.md has no Blood-oil Frenzy row");
        lines.Insert(frenzy + 1, $"| Call Spirits | Shaman | Summon | — | {radius} | 1.0 s | 50 s | — | Calls 3 War-dogs beside the caster for 20 s |");

        Result r = Compare(data, data.Abilities, "teblor", lines.ToArray());

        string[] radiusProblems = r.Problems.Where(p => p.Contains("'Call Spirits' Radius:", StringComparison.Ordinal)).ToArray();
        if (want == null) Assert.True(radiusProblems.Length == 0, string.Join("\n", radiusProblems));
        else Assert.Contains(radiusProblems, p => p.Contains(want, StringComparison.Ordinal));
        // Not vacuous: the row was read (its Range "—" and Kind pass on both shapes, so no other number column is named).
        Assert.DoesNotContain(r.Problems, p => p.Contains("'Call Spirits' Ability:", StringComparison.Ordinal));
        Assert.DoesNotContain(r.Problems, p => Regex.IsMatch(p, "'Call Spirits' (Kind|Range|Cast|Cooldown|Duration):", RegexOptions.CultureInvariant));
    }

    [Fact]
    public void AnUnknownPageRow_Fails_ButAPendingOneDoesNot()
    {
        // Two renamed copies of the Sandstorm row: the unknown one fails, the one named in the allowance is only reported.
        var lines = PageTables.FactionLines("whirlwind").ToList();
        int row = lines.FindIndex(l => l.StartsWith("| Sandstorm |", StringComparison.Ordinal));
        Assert.True(row >= 0, "whirlwind.md has no Sandstorm row");
        lines.Insert(row + 1, lines[row].Replace("| Sandstorm |", "| Grenado |", StringComparison.Ordinal));
        lines.Insert(row + 1, lines[row].Replace("| Sandstorm |", "| Dust Devil |", StringComparison.Ordinal));

        Result r = Compare(Data, Data.Abilities, "whirlwind", lines.ToArray(), pendingAbilities: new[] { "Dust Devil" });

        Assert.Contains(r.Problems, p => p.Contains("Grenado", StringComparison.Ordinal));
        Assert.Single(r.Problems);
        Assert.Contains(r.Reports, l => l.Contains("Dust Devil", StringComparison.Ordinal) && l.Contains("pending", StringComparison.Ordinal));
    }

    /// <summary>
    /// D10a criterion 2 / D10b criterion 3, kept after Sandstorm's pin (D10c): an ability landing while still in the allowance
    /// (here the real Sandstorm with its cells deliberately off from the page) passes with report lines naming it.
    /// </summary>
    [Fact]
    public void ALandedPendingAbility_PassesWithAReportLine()
    {
        var abilities = WithSandstorm(a => CopyAll(a, radius: 5, effects: ImmutableArray.Create(new AbilityEffect
        {
            Kind = AbilityEffectKind.ApplyStatus,
            DamageType = -1,
            Status = Data.Statuses.Single(s => s.Key == "burning").Id,
            Magnitude = 3,
            DurationTicks = SimConstants.TicksPerSecond,
        })));

        Result r = Compare(Data, abilities, "whirlwind", PageTables.FactionLines("whirlwind"), pendingAbilities: new[] { "Sandstorm" });
        foreach (string line in r.Reports) _out.WriteLine(line);

        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
        Assert.Contains(r.Reports, l => l.Contains("Sandstorm", StringComparison.Ordinal) && l.Contains("landed", StringComparison.Ordinal));
        Assert.Contains(r.Reports, l => l.Contains("Sandstorm", StringComparison.Ordinal) && l.Contains("Radius", StringComparison.Ordinal));
        Assert.Contains(r.Reports, l => l.Contains("Sandstorm", StringComparison.Ordinal) && l.Contains("Effect", StringComparison.Ordinal));
    }

    [Fact]
    public void Sandstorm_IsLoaded_AndStrictlyPinned()
    {
        AbilityDef sandstorm = Assert.Single(Data.Abilities, a => a.DisplayName == "Sandstorm");
        Assert.DoesNotContain("Sandstorm", PendingAbilities);
        Assert.Contains(sandstorm.Effects, e => e.Kind == AbilityEffectKind.CreateZone && e.ZoneStatuses.Length > 0);
    }

    /// <summary>The loaded abilities with Sandstorm replaced by <paramref name="edit"/>'s copy.</summary>
    public static ImmutableArray<AbilityDef> WithSandstorm(Func<AbilityDef, AbilityDef> edit) => With("Sandstorm", edit);

    /// <summary>A copy of <paramref name="a"/> with any of its numbers, <c>affects</c> or effects replaced.</summary>
    public static AbilityDef CopyAll(AbilityDef a, float? range = null, float? radius = null, int? castTicks = null, int? cooldownTicks = null,
        int? durationTicks = null, AbilityAffects? affects = null, ImmutableArray<AbilityEffect>? effects = null)
    {
        ImmutableArray<AbilityEffect> fx = effects ?? a.Effects;
        return new AbilityDef
        {
            Id = a.Id, Key = a.Key, Faction = a.Faction, DisplayName = a.DisplayName, Description = a.Description, Kind = a.Kind,
            Range = range ?? a.Range, Radius = radius ?? a.Radius, CastTicks = castTicks ?? a.CastTicks,
            CooldownTicks = cooldownTicks ?? a.CooldownTicks, DurationTicks = durationTicks ?? a.DurationTicks,
            Affects = affects ?? a.Affects, Effects = fx,
            HitsBuildings = fx.Any(e => e.Kind == AbilityEffectKind.Damage && e.Buildings),
            ZoneEffect = ZoneIndex(fx),
        };
    }

    private static int ZoneIndex(ImmutableArray<AbilityEffect> effects)
    {
        for (int i = 0; i < effects.Length; i++) if (effects[i].Kind == AbilityEffectKind.CreateZone) return i;
        return -1;
    }

    /// <summary>Sandstorm's zone effect with its statuses (and blocks-vision flag) edited.</summary>
    private static AbilityDef EditZone(AbilityDef a, Func<AbilityEffect, AbilityEffect> edit) =>
        CopyAll(a, effects: a.Effects.Select(e => e.Kind == AbilityEffectKind.CreateZone ? edit(e) : e).ToImmutableArray());

    private static int StatusId(string key) => Data.Statuses.Single(s => s.Key == key).Id;

    /// <summary>
    /// D10c criterion 1, the data side: one Sandstorm field changed in memory fails naming 'Sandstorm' and the field against
    /// the unchanged whirlwind.md row.
    /// </summary>
    [Theory]
    [InlineData("range", "Range")]
    [InlineData("radius", "Radius")]
    [InlineData("cast", "Cast")]
    [InlineData("cooldown", "Cooldown")]
    [InlineData("duration", "Duration")]
    [InlineData("affects-own", "Effect affects")]
    [InlineData("affects-all", "Effect affects")]
    [InlineData("blocksVision", "Effect blocksVision")]
    [InlineData("drop-blinded", "Effect status")]
    [InlineData("drop-slowed", "Effect status")]
    [InlineData("slow-magnitude", "Effect magnitude")]
    [InlineData("add-burning", "Effect status")]
    [InlineData("blinded-to-burning", "Effect status")]
    [InlineData("damage", "Effect amount")]
    public void AMutatedSandstormField_FailsNamingSandstormAndTheField(string mutant, string column)
    {
        int ticks = SimConstants.TicksPerSecond;
        ImmutableArray<AbilityDef> abilities = WithSandstorm(a => mutant switch
        {
            "range" => CopyAll(a, range: 20),
            "radius" => CopyAll(a, radius: 5),
            "cast" => CopyAll(a, castTicks: a.CastTicks + 4),
            "cooldown" => CopyAll(a, cooldownTicks: 30 * ticks),
            "duration" => CopyAll(a, durationTicks: 10 * ticks),
            "affects-own" => CopyAll(a, affects: AbilityAffects.OwnUnits),
            "affects-all" => CopyAll(a, affects: AbilityAffects.AllUnits),
            "blocksVision" => EditZone(a, e => e with { BlocksVision = false }),
            "drop-blinded" => EditZone(a, e => e with { ZoneStatuses = e.ZoneStatuses.RemoveAll(z => z.Status == StatusId("blinded")) }),
            "drop-slowed" => EditZone(a, e => e with { ZoneStatuses = e.ZoneStatuses.RemoveAll(z => z.Status == StatusId("slowed")) }),
            "slow-magnitude" => EditZone(a, e => e with { ZoneStatuses = e.ZoneStatuses.Select(z => z.Status == StatusId("slowed") ? z with { Magnitude = 0.4f } : z).ToImmutableArray() }),
            "add-burning" => EditZone(a, e => e with { ZoneStatuses = e.ZoneStatuses.Add(new ZoneStatus { Status = StatusId("burning"), Magnitude = 5, DurationTicks = ticks }) }),
            "blinded-to-burning" => EditZone(a, e => e with { ZoneStatuses = e.ZoneStatuses.Select(z => z.Status == StatusId("blinded") ? new ZoneStatus { Status = StatusId("burning"), Magnitude = 5, DurationTicks = ticks } : z).ToImmutableArray() }),
            _ => CopyAll(a, effects: a.Effects.Add(new AbilityEffect { Kind = AbilityEffectKind.Damage, DamageType = 0, Amount = 10, Status = -1 })),
        });

        Result r = Compare(Data, abilities, "whirlwind", PageTables.FactionLines("whirlwind"));

        Assert.True(r.Problems.Any(p => p.Contains("'Sandstorm' " + column, StringComparison.Ordinal)),
            $"no problem naming 'Sandstorm' {column}:\n" + string.Join("\n", r.Problems));
    }

    /// <summary>D10c criterion 1, the page side: one whirlwind.md Sandstorm cell changed in memory fails naming 'Sandstorm' and the field.</summary>
    [Theory]
    [InlineData("Range", "| 18 |", "| 20 |")]
    [InlineData("Radius", "| 6 m |", "| 5 m |")]
    [InlineData("Cast", "| 1.2 s |", "| 1.5 s |")]
    [InlineData("Cooldown", "| 45 s |", "| 30 s |")]
    [InlineData("Duration", "| 12 s |", "| 10 s |")]
    [InlineData("Duration", "| 12 s |", "| — |")]
    [InlineData("Unit", "| Priest of the Whirlwind |", "| Zealot |")]
    [InlineData("Kind", "| Target ground (zone) |", "| Target unit |")]
    [InlineData("Effect affects", "Enemy units inside", "Non-Whirlwind units inside")]
    [InlineData("Effect affects", "Enemy units inside", "Units inside")]
    [InlineData("Effect blocksVision", " Enemies outside can't see into the storm.", "")]
    [InlineData("Effect status", "Blinded and Slowed 30%", "Slowed 30%")]
    [InlineData("Effect status", "Blinded and Slowed 30%", "Blinded")]
    [InlineData("Effect status", "Blinded and Slowed 30%", "Blinded, Burning and Slowed 30%")]
    [InlineData("Effect magnitude", "Slowed 30%", "Slowed 40%")]
    [InlineData("Effect magnitude", "Slowed 30%", "Slowed")]
    [InlineData("Effect buildings", "No effect on buildings", "full damage to buildings")]
    [InlineData("Effect amount", "Slowed 30%.", "Slowed 30% and take 20 magic damage.")]
    public void AMutatedSandstormCell_FailsNamingSandstormAndTheField(string column, string cell, string mutant)
    {
        string[] lines = PageTables.FactionLines("whirlwind");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Sandstorm |", StringComparison.Ordinal));
        Assert.True(row >= 0 && lines[row].Contains(cell, StringComparison.Ordinal), $"whirlwind.md's Sandstorm row has no '{cell}'");
        lines[row] = lines[row].Replace(cell, mutant, StringComparison.Ordinal);

        Result r = Compare(Data, Data.Abilities, "whirlwind", lines);

        Assert.True(r.Problems.Any(p => p.Contains("'Sandstorm' " + column, StringComparison.Ordinal)),
            $"no problem naming 'Sandstorm' {column}:\n" + string.Join("\n", r.Problems));
    }

    /// <summary>The Sandstorm Effect cell read in other orders and wordings still passes (a zone's phrases are not positional).</summary>
    [Theory]
    [InlineData("No effect on buildings. Enemies outside cannot see in; enemy units inside are Slowed by 30% and Blinded")]
    [InlineData("Blinded and Slowed 30 %: enemy units inside. Enemies outside can't see into the storm. No effect on buildings")]
    public void AReorderedSandstormEffect_Passes(string effect)
    {
        string[] lines = PageTables.FactionLines("whirlwind");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Sandstorm |", StringComparison.Ordinal));
        string[] cells = PageTables.Cells(lines[row]);
        cells[^1] = effect;
        lines[row] = "| " + string.Join(" | ", cells) + " |";

        Result r = Compare(Data, Data.Abilities, "whirlwind", lines);

        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
    }

    [Fact]
    public void EveryAbilityAndStatusDescription_StatesItsOwnDataNumbersInTheirRoles()
    {
        var reports = new List<string>();
        List<string> problems = DescriptionProblems(Data, Data.Abilities, Data.Statuses, reports);
        foreach (string line in reports) _out.WriteLine(line);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    /// <summary>
    /// The loaded abilities and statuses with <paramref name="text"/> replaced by <paramref name="mutant"/> in the description
    /// of the ability or status <paramref name="key"/> (which must contain it).
    /// </summary>
    public static (ImmutableArray<AbilityDef> Abilities, ImmutableArray<StatusDef> Statuses) WithDescription(string key, string text, string mutant,
        GameData? data = null)
    {
        ImmutableArray<AbilityDef> abilities = (data ?? Data).Abilities;
        ImmutableArray<StatusDef> statuses = (data ?? Data).Statuses;
        StatusDef? s = statuses.SingleOrDefault(x => x.Key == key);
        if (s != null)
        {
            Assert.Contains(text, s.Description, StringComparison.Ordinal);
            statuses = statuses.SetItem(s.Id, CopyStatus(s, s.Description.Replace(text, mutant, StringComparison.Ordinal)));
        }
        else
        {
            AbilityDef a = abilities.Single(x => x.Key == key);
            Assert.Contains(text, a.Description, StringComparison.Ordinal);
            AbilityDef c = CopyAll(a);
            abilities = abilities.SetItem(abilities.IndexOf(a), new AbilityDef
            {
                Id = c.Id, Key = c.Key, Faction = c.Faction, DisplayName = c.DisplayName, Description = a.Description.Replace(text, mutant, StringComparison.Ordinal),
                Kind = c.Kind, Range = c.Range, Radius = c.Radius, CastTicks = c.CastTicks, CooldownTicks = c.CooldownTicks,
                DurationTicks = c.DurationTicks, Affects = c.Affects, Effects = c.Effects, HitsBuildings = c.HitsBuildings, ZoneEffect = c.ZoneEffect,
            });
        }
        return (abilities, statuses);
    }

    /// <summary>A copy of <paramref name="s"/> with another description (StatusDef has no <c>with</c>).</summary>
    private static StatusDef CopyStatus(StatusDef s, string description) => new()
    {
        Id = s.Id, Key = s.Key, DisplayName = s.DisplayName, Description = description, Kind = s.Kind, DamageType = s.DamageType, Sight = s.Sight, Reach = s.Reach,
        DamageBonus = s.DamageBonus, OnEndStatus = s.OnEndStatus, OnEndMagnitude = s.OnEndMagnitude, OnEndTicks = s.OnEndTicks,
        StateHashId = s.StateHashId,
    };

    /// <summary>D10c: the description pin can fail, by name, for a stale number in an ability or a status tooltip.</summary>
    [Theory]
    [InlineData("cusser", "120 siege", "100 siege")]
    [InlineData("telas_fire", "for 4 seconds", "for 5 seconds")]
    [InlineData("sandstorm", "Slowed by 30%", "Slowed by 40%")]
    [InlineData("sandstorm", "for 12 seconds", "for 10 seconds")]
    [InlineData("cusser", "take half", "take a quarter")]
    [InlineData("blinded", "drops to 2 m", "drops to 4 m")]
    [InlineData("blinded", "more than 3 m", "more than 5 m")]
    public void AStaleNumberInADescription_FailsNamingIt(string key, string text, string mutant)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription(key, text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        Assert.True(problems.Any(p => p.StartsWith(key + " description", StringComparison.Ordinal)),
            $"no description problem for '{key}':\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// BUG-0410 (D-H2 criterion 1): a description number that equals another data field (or no field of its role) fails,
    /// naming the entry, the number and the role its words give it.
    /// </summary>
    [Theory]
    [InlineData("sandstorm", "for 12 seconds", "for 18 seconds", "'18 seconds'", "duration")]        // the range, as a duration
    [InlineData("sandstorm", "for 12 seconds", "for 45 seconds", "'45 seconds'", "duration")]        // the cooldown, as a duration
    [InlineData("sandstorm", "for 12 seconds", "for 1 second", "'1 second'", "duration")]            // the zone statuses' linger, as the zone's life
    [InlineData("sandstorm", "Slowed by 30%", "Slowed by 45%", "'45%'", "percentage")]              // the cooldown, as a percentage
    [InlineData("sandstorm", "Slowed by 30%", "Slowed by 12%", "'12%'", "percentage")]              // the duration, as a percentage
    [InlineData("telas_fire", "4 seconds", "4 m", "'4 m'", "distance")]                              // the burn, as a distance
    [InlineData("telas_fire", "for 4 seconds", "for 16 seconds", "'16 seconds'", "duration")]        // the range, as a duration
    [InlineData("telas_fire", "taking 10 magic damage a second", "taking 4 magic damage a second", "'4'", "damage per second")]
    [InlineData("cusser", "120 siege damage", "45 siege damage", "'45'", "damage amount")]           // the cooldown, as damage
    [InlineData("cusser", "in the area", "in a 45 m area", "'45 m'", "distance")]                    // the cooldown, as a distance
    [InlineData("blinded", "drops to 2 m", "drops to 2 seconds", "'2 seconds'", "duration")]         // a status has no duration of its own
    public void ADescriptionNumberInTheWrongRole_FailsNamingEntryNumberAndRole(string key, string text, string mutant, string number, string role)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription(key, text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        Assert.True(problems.Any(p => p.StartsWith(key + " description", StringComparison.Ordinal) && p.Contains(number, StringComparison.Ordinal)
                && p.Contains("reads as a " + role, StringComparison.Ordinal)),
            $"no '{key}' problem naming {number} as a {role}:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// The duration words choose the field (BUG-0410): "45 s cooldown", "every 45 s", "recharges in 45 s" are the cooldown,
    /// "takes 1.2 s to cast" the cast, "lingers 1 s after leaving" a zone status's duration; each passes with the right
    /// number and fails with the number of another field.
    /// </summary>
    [Theory]
    [InlineData(" (45 s cooldown)", true)]
    [InlineData(" (12 s cooldown)", false)]
    [InlineData(" Usable every 45 seconds.", true)]
    [InlineData(" Usable every 12 seconds.", false)]
    [InlineData(" Recharges in 45 s.", true)]
    [InlineData(" Cooldown of 45 s.", true)]
    [InlineData(" Takes 1.2 s to cast.", true)]
    [InlineData(" Takes 12 s to cast.", false)]
    [InlineData(" Both linger 1 s after a unit leaves.", true)]
    [InlineData(" Blinded for 1 second after leaving the storm.", true)]
    [InlineData(" Blinded for 12 seconds after leaving the storm.", false)]
    [InlineData(" Range 18 m, radius 6 m.", true)]
    [InlineData(" Radius 7 m.", false)]
    public void TheWordsAroundADuration_ChooseItsField(string sentence, bool passes)
    {
        AbilityDef a = Data.Abilities.Single(x => x.Key == "sandstorm");
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription("sandstorm", a.Description, a.Description + sentence);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        if (passes) Assert.True(problems.Count == 0, string.Join("\n", problems));
        else Assert.Contains(problems, p => p.StartsWith("sandstorm description", StringComparison.Ordinal));
    }

    /// <summary>
    /// BUG-0440: four more wordings bind their number to the field they name, so the wrong number fails as that role and the
    /// right one passes. "(cooldown: N s)" with a colon is the cooldown; "N-second" / "N-metre" carry their unit word; "dmg"
    /// is a damage word; the linger reading is the number's own phrase ("linger N s", "N s after &lt;someone&gt; leaves"),
    /// not anything else in its clause. Sandstorm: duration 12 s, cooldown 45 s, range 18 m, radius 6 m, zone statuses
    /// linger 1 s; Telas Fire: 10 magic damage a second for 4 s; Cusser: 120 siege damage, cooldown 45 s.
    /// </summary>
    [Theory]
    [InlineData("sandstorm", "Slowed by 30%", "Slowed by 30% (cooldown: 12 s)", "'12 s'", "cooldown")]
    [InlineData("sandstorm", "Slowed by 30%", "Slowed by 30% (cooldown: 45 s)", null, null)]
    [InlineData("sandstorm", "Slowed by 30%", "Slowed by 30% (recharge: 45 s)", null, null)]
    [InlineData("sandstorm", "a sandstorm for 12 seconds", "an 18-second sandstorm", "'18-second'", "duration")]
    [InlineData("sandstorm", "a sandstorm for 12 seconds", "a 12-second sandstorm", null, null)]
    [InlineData("sandstorm", "a sandstorm for 12 seconds", "a 45-metre sandstorm for 12 seconds", "'45-metre'", "distance")]
    [InlineData("sandstorm", "a sandstorm for 12 seconds", "a 6-metre sandstorm for 12 seconds", null, null)]
    [InlineData("telas_fire", "taking 10 magic damage a second", "taking 4 magic dmg a second", "'4'", "damage per second")]
    [InlineData("telas_fire", "taking 10 magic damage a second", "taking 10 magic dmg a second", null, null)]
    [InlineData("cusser", "120 siege damage", "45 siege dmg", "'45'", "damage amount")]
    [InlineData("cusser", "120 siege damage", "120 siege dmg", null, null)]
    [InlineData("sandstorm", "Your own units are unaffected.", "Your own units are unaffected. Blinded for 1 second after a unit leaves.", null, null)]
    [InlineData("sandstorm", "Your own units are unaffected.", "Your own units are unaffected. Blinded for 12 seconds after a unit leaves.", "'12 seconds'", "lingering duration")]
    [InlineData("sandstorm", "for 12 seconds:", "for 12 seconds and its effects linger after it leaves:", null, null)]
    [InlineData("sandstorm", "for 12 seconds:", "for 1 second and its effects linger after it leaves:", "'1 second'", "duration")]
    public void BUG0440_AWordingNamesItsField(string key, string text, string mutant, string? number, string? role)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription(key, text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        if (number == null) Assert.True(problems.Count == 0, string.Join("\n", problems));
        else
            Assert.True(problems.Any(p => p.StartsWith(key + " description", StringComparison.Ordinal) && p.Contains(number, StringComparison.Ordinal)
                    && p.Contains("reads as a " + role, StringComparison.Ordinal)),
                $"no '{key}' problem naming {number} as a {role}:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// BUG-0500: a linger noun right after the number ("a 1 s linger") or the linger verb four words before it ("linger on a
    /// unit for 1 s") reads the zone statuses' 1 s, so the right number passes and the storm's 12 s fails as a lingering
    /// duration; a linger five words back is outside the number's phrase and reads as the storm's duration again.
    /// </summary>
    [Theory]
    [InlineData(" A 1 s linger after leaving.", null)]
    [InlineData(" A 1-second linger after leaving.", null)]
    [InlineData(" The effects linger on a unit for 1 s.", null)]
    [InlineData(" A 12 s linger after leaving.", "lingering duration")]
    [InlineData(" A 12-second linger after leaving.", "lingering duration")]
    [InlineData(" The effects linger on a unit for 12 s.", "lingering duration")]
    [InlineData(" The effects linger on a unit for a while, 1 s.", "duration")]
    public void BUG0500_ALingerWordAfterTheNumberOrFourWordsBefore_ReadsAsLingering(string sentence, string? role)
    {
        const string Anchor = "Your own units are unaffected.";
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription("sandstorm", Anchor, Anchor + sentence);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        if (role == null) Assert.True(problems.Count == 0, sentence + "\n" + string.Join("\n", problems));
        else Assert.True(problems.Any(p => p.StartsWith("sandstorm description", StringComparison.Ordinal) && p.Contains("reads as a " + role + ",", StringComparison.Ordinal)),
            $"no sandstorm problem reading as a {role}:\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// D44 (shadow.md D43 Q2): a spawn effect's lifetime reads as a duration and its count as a plain number, so Summon Wraiths'
    /// shipped description passes as written, and a wrong count, a wrong lifetime, or the lifetime given as another role, fails
    /// naming the number. Before D44 the description failed as written ("'3' has no unit word", "'20 seconds' reads as a duration").
    /// </summary>
    [Theory]
    [InlineData("Summons 3 Wraiths", "Summons 3 Wraiths", null, null)]
    [InlineData("for 20 seconds", "for 20 seconds", null, null)]
    [InlineData("Summons 3 Wraiths", "Summons 2 Wraiths", "'2'", "no unit word")]
    [InlineData("Summons 3 Wraiths", "Summons 20 Wraiths", null, null)]                                 // the lifetime's number, unworded: one of its numbers
    [InlineData("for 20 seconds", "for 25 seconds", "'25 seconds'", "reads as a duration")]
    [InlineData("for 20 seconds", "for 3 seconds", "'3 seconds'", "reads as a duration")]               // the count, as a duration
    [InlineData("for 20 seconds", "for 50 seconds", "'50 seconds'", "reads as a duration")]             // the cooldown, as a duration
    [InlineData("for 20 seconds", "for 20 m", "'20 m'", "reads as a distance")]                         // the lifetime, as a distance
    public void ASpawnsCountAndLifetime_AreReadInTheirRoles(string text, string mutant, string? number, string? role)
    {
        Assert.True(Data.FindAbility("summon_wraiths") >= 0, "the shipped data has no summon_wraiths");
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription("summon_wraiths", text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities.Where(a => a.Key == "summon_wraiths"), statuses);

        if (number == null) Assert.True(problems.Count == 0, string.Join("\n", problems));
        else Assert.True(problems.Any(p => p.StartsWith("summon_wraiths description: " + number, StringComparison.Ordinal) && p.Contains(role!, StringComparison.Ordinal)),
            $"no summon_wraiths problem naming {number} ({role}):\n" + string.Join("\n", problems));
    }

    /// <summary>A number with no unit or damage word is still checked as before: one of the entry's data numbers, any role.</summary>
    [Theory]
    [InlineData("Calls up a sandstorm", "Calls up 6 sandstorms", true)]
    [InlineData("Calls up a sandstorm", "Calls up 7 sandstorms", false)]
    public void ANumberWithNoRoleWord_MustBeOneOfTheDataNumbers(string text, string mutant, bool passes)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription("sandstorm", text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        if (passes) Assert.True(problems.Count == 0, string.Join("\n", problems));
        else Assert.Contains(problems, p => p.StartsWith("sandstorm description: '7'", StringComparison.Ordinal) && p.Contains("no unit word", StringComparison.Ordinal));
    }

    /// <summary>
    /// A status still in <see cref="PendingStatuses"/> (here an in-memory Regenerating of a kind no check knows, stating
    /// numbers) only reports its description numbers, never fails: the data track pins a landed status's text later.
    /// </summary>
    [Fact]
    public void APendingStatusDescription_ReportsItsNumbers_ButNeverFails()
    {
        var regen = new StatusDef
        {
            Id = Data.Statuses.Length, Key = "regenerating", DisplayName = "Regenerating", Description = "Heals 5 hp a second for 10 s, 50% faster.",
            Kind = (StatusKind)99,
        };
        var reports = new List<string>();

        List<string> problems = DescriptionProblems(Data, Data.Abilities, Data.Statuses.Add(regen), reports);

        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.Contains(reports, l => l.StartsWith("regenerating description", StringComparison.Ordinal) && l.Contains("pending", StringComparison.Ordinal));
    }

    /// <summary>
    /// D10b QA note (D-H2 criterion 2): <see cref="Compare"/> and <see cref="CompareStatuses"/> resolve applied statuses
    /// through the list they are given, so an in-memory ability applying an in-memory status compares without a throw and
    /// names the right problems: the page's Burning text is a status nothing applies, the new status's text is missing,
    /// and the new status has no docs/02 row nor lists the ability as a source.
    /// </summary>
    [Fact]
    public void AnInMemoryAbilityApplyingAnInMemoryStatus_ComparesThroughThePassedList()
    {
        var dazed = new StatusDef { Id = Data.Statuses.Length, Key = "dazed", DisplayName = "Dazed", Description = "Moves more slowly.", Kind = StatusKind.Slow };
        ImmutableArray<StatusDef> statuses = Data.Statuses.Add(dazed);
        ImmutableArray<AbilityDef> abilities = With("Telas Fire", a => Copy(a, ImmutableArray.Create(new AbilityEffect
        {
            Kind = AbilityEffectKind.ApplyStatus, DamageType = -1, Status = dazed.Id, Magnitude = 0.2f, DurationTicks = 4 * SimConstants.TicksPerSecond,
        }), a.DurationTicks));
        string[] lines = PageTables.FactionLines("malazan");
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);

        Result page = Compare(Data, abilities, "malazan", lines, statuses: statuses);
        Result docs = CompareStatuses(Data, statuses, abilities, rows);

        Assert.Contains(page.Problems, p => p.Contains("'Telas Fire' Effect:", StringComparison.Ordinal) && p.Contains("'Dazed 20%'", StringComparison.Ordinal));
        Assert.Contains(page.Problems, p => p.Contains("'Telas Fire' Effect status", StringComparison.Ordinal) && p.Contains("'Burning'", StringComparison.Ordinal));
        Assert.Contains(docs.Problems, p => p.Contains("'dazed' (Dazed): no docs/02", StringComparison.Ordinal));

        // The page row saying what the in-memory ability does passes on Effect; a docs/02 Dazed row listing it passes too.
        int row = Array.FindIndex(lines, l => l.StartsWith("| Telas Fire |", StringComparison.Ordinal));
        string[] cells = PageTables.Cells(lines[row]);
        cells[^1] = "Enemy units in the area are Dazed 20%. No effect on buildings";
        lines[row] = "| " + string.Join(" | ", cells) + " |";
        string[][] withDazed = rows.Append(new[] { "Dazed", "Movement speed × (1 - magnitude)", "Telas Fire" }).ToArray();

        Result fixedPage = Compare(Data, abilities, "malazan", lines, statuses: statuses);
        Result fixedDocs = CompareStatuses(Data, statuses, abilities, withDazed);

        Assert.DoesNotContain(fixedPage.Problems, p => p.Contains("'Telas Fire' Effect", StringComparison.Ordinal));
        Assert.True(fixedDocs.Problems.Count == 0, string.Join("\n", fixedDocs.Problems));
    }

    /// <summary>The same through a zone: an in-memory Sandstorm whose zone applies an in-memory status names it by the passed list.</summary>
    [Fact]
    public void AnInMemoryZoneStatus_ComparesThroughThePassedList()
    {
        var dazed = new StatusDef { Id = Data.Statuses.Length, Key = "dazed", DisplayName = "Dazed", Description = "", Kind = StatusKind.Slow };
        ImmutableArray<StatusDef> statuses = Data.Statuses.Add(dazed);
        ImmutableArray<AbilityDef> abilities = WithSandstorm(a => EditZone(a, e => e with
        {
            ZoneStatuses = e.ZoneStatuses.Add(new ZoneStatus { Status = dazed.Id, Magnitude = 0.2f, DurationTicks = SimConstants.TicksPerSecond }),
        }));

        Result r = Compare(Data, abilities, "whirlwind", PageTables.FactionLines("whirlwind"), statuses: statuses);

        Assert.Contains(r.Problems, p => p.Contains("'Sandstorm' Effect status", StringComparison.Ordinal) && p.Contains("'Dazed'", StringComparison.Ordinal));
    }

    /// <summary>
    /// BUG-0410: each number in an ability's or a status's <c>description</c> is checked against the data field its words
    /// name (its <see cref="Role"/>), so a stale number that happens to equal another field still fails. "&lt;n&gt; s" /
    /// "seconds" is a duration: "&lt;n&gt; s cooldown" / "every &lt;n&gt; s" the cooldown, "&lt;n&gt; s to cast" the cast
    /// time, "lingers &lt;n&gt; s" / "&lt;n&gt; s after leaving" a zone status's duration, anything else ("for &lt;n&gt; s")
    /// the ability's duration or an applied status's. "&lt;n&gt; m" / "metres" is a distance: the range or radius (a status:
    /// sight or reach). "&lt;n&gt;%" is a magnitude x 100 or the friendly fire x 100. "&lt;n&gt; [type] damage" is a damage
    /// amount, "... damage a second" (or "/s") a damage-over-time magnitude. A number no shape claims must still be one of
    /// the entry's data numbers. A status row's damage bonus and aftermath (its own, or an applied status's) are read from
    /// their own phrases and must be stated (BUG-1330, <see cref="RoleProblems"/>).
    /// "half" / "a quarter" of the hit is the data's friendly fire. The words around the numbers
    /// (who, buildings, which status) are not parsed here; the page pins hold those. A status still in
    /// <see cref="PendingStatuses"/> (one the data track hasn't pinned) goes to <paramref name="reports"/>, never fails.
    /// Statuses are resolved through <paramref name="statuses"/>, so in-memory statuses work.
    /// </summary>
    public static List<string> DescriptionProblems(GameData data, IEnumerable<AbilityDef> abilities, IReadOnlyList<StatusDef> statuses,
        List<string>? reports = null)
    {
        var problems = new List<string>();
        foreach (AbilityDef a in abilities)
        {
            Dictionary<Role, List<double>> roles = NoRoles();
            roles[Role.Distance].AddRange(new double[] { a.Range, a.Radius });
            roles[Role.Cast].Add(Seconds(a.CastTicks));
            roles[Role.Cooldown].Add(Seconds(a.CooldownTicks));
            if (a.DurationTicks > 0) roles[Role.Duration].Add(Seconds(a.DurationTicks));
            double ff = 0;
            var aftermath = new List<string>();
            foreach (AbilityEffect e in a.Effects)
            {
                if (e.Kind == AbilityEffectKind.Damage)
                {
                    roles[Role.Damage].Add(e.Amount);
                    if (e.FriendlyFire > 0) roles[Role.Percent].Add(e.FriendlyFire * 100.0);
                    ff = Math.Max(ff, e.FriendlyFire);
                }
                if (e.Kind == AbilityEffectKind.ApplyStatus)
                    AddStatusNumbers(roles, statuses, e.Status, e.Magnitude, e.DurationTicks, Role.Duration, aftermath);
                if (e.Kind == AbilityEffectKind.CreateZone && !e.ZoneStatuses.IsDefault)
                    foreach (ZoneStatus z in e.ZoneStatuses) AddStatusNumbers(roles, statuses, z.Status, z.Magnitude, z.DurationTicks, Role.Lingering, aftermath);
                // D44 (shadow.md D43 Q2): a spawn's lifetime is how long its units last, read as a duration ("They fight for 20
                // seconds"); its count is a plain number ("Summons 3 Wraiths"), in a role of its own so no unit word claims it.
                if (e.Kind == AbilityEffectKind.Spawn)
                {
                    roles[Role.Duration].Add(Seconds(e.LifetimeTicks));
                    roles[Role.Count].Add(e.Count);
                }
            }
            RoleProblems(a.Key, a.Description, roles, aftermath, problems);
            foreach ((string word, double fraction) in new[] { ("half", 0.5), ("a quarter", 0.25) })
                if (Regex.IsMatch(a.Description, @"\btake " + word + @"\b", RegexOptions.CultureInvariant) && Math.Abs(ff - fraction) > 1e-4)
                    problems.Add($"{a.Key} description says 'take {word}', data friendlyFire {FactionPage.Text(Math.Round(ff, 4))}");
            if (ff > 0 && !Regex.IsMatch(a.Description, @"\btake (?:half|a quarter|\d+(?:\.\d+)? ?%)", RegexOptions.CultureInvariant))
                problems.Add($"{a.Key} description: data friendlyFire {FactionPage.Text(Math.Round(ff, 4))}, the text doesn't say what own units take");
        }
        foreach (StatusDef s in statuses)
        {
            // A status's own numbers are a blind's sight and reach; its magnitude and duration belong to whoever applies it.
            Dictionary<Role, List<double>> roles = NoRoles();
            if (s.Sight > 0) roles[Role.Distance].Add(s.Sight);
            if (s.Reach > 0) roles[Role.Distance].Add(s.Reach);
            // D30 (M7-4): a frenzied row's damage bonus and its aftermath are the row's own numbers.
            var aftermath = new List<string>();
            AddRowNumbers(roles, statuses, s, aftermath);
            var found = new List<string>();
            RoleProblems(s.Key, s.Description, roles, aftermath, found);
            if (!PendingStatuses.Contains(s.DisplayName)) problems.AddRange(found);
            else reports?.AddRange(found.Select(f => f + " (pending status: reported, not failed)"));
        }
        return problems;
    }

    /// <summary>
    /// The data field a description number's words name (BUG-0410). The three before <see cref="Count"/> (BUG-1330) are a status row's own numbers,
    /// each read only from its own phrase and each required to be stated: <see cref="DamageBonus"/> "N% more damage",
    /// <see cref="AftermathPercent"/> "Slowed N%" (the <c>onEnd</c> status's name) and <see cref="AftermathDuration"/> the
    /// "for N seconds" right after it.
    /// <see cref="Count"/> (D44) is a spawn effect's count: a number with no unit word, never a role a word gives.
    /// </summary>
    public enum Role { Duration, Lingering, Cooldown, Cast, Distance, Percent, Damage, DamageRate, DamageBonus, AftermathPercent, AftermathDuration, Count }

    /// <summary>The roles whose every data number the description must state (BUG-1330: a row number the text never states is a problem).</summary>
    private static readonly Role[] MustState = { Role.DamageBonus, Role.AftermathPercent, Role.AftermathDuration };

    private static Dictionary<Role, List<double>> NoRoles() => Enum.GetValues<Role>().ToDictionary(r => r, _ => new List<double>());

    private static string RoleText(Role role) => role switch
    {
        Role.Duration => "duration",
        Role.Lingering => "lingering duration",
        Role.Cooldown => "cooldown",
        Role.Cast => "cast time",
        Role.Distance => "distance (range / radius / sight / reach)",
        Role.Percent => "percentage (magnitude / friendly fire x 100)",
        Role.Damage => "damage amount",
        Role.DamageBonus => "percentage (damage bonus x 100: 'N% more damage')",
        Role.AftermathPercent => "percentage (the aftermath's magnitude x 100: '<onEnd status> N%')",
        Role.AftermathDuration => "duration (the aftermath's: '<onEnd status> N% for N seconds')",
        Role.Count => "count (a spawn's units)",
        _ => "damage per second",
    };

    /// <summary>
    /// An applied (or zone) status's magnitude and duration, filed under the roles its kind's text would use, and (D30) the
    /// status row's own numbers (<see cref="AddRowNumbers"/>), so an ability's text states its status's damage bonus and
    /// aftermath ("20% more damage, then Slowed 20% for 4 s"); the aftermath status's name goes to <paramref name="aftermath"/>.
    /// </summary>
    private static void AddStatusNumbers(Dictionary<Role, List<double>> roles, IReadOnlyList<StatusDef> statuses, int status, float magnitude,
        int durationTicks, Role durationRole, List<string> aftermath)
    {
        roles[durationRole].Add(Seconds(durationTicks));
        // A damage over time's magnitude is damage per second; any other magnitude (a slow's fraction) reads as a percentage.
        // A status id outside the list (the loader rejects those) gets both readings rather than a throw.
        bool known = status >= 0 && status < statuses.Count;
        bool dot = known && statuses[status].Kind == StatusKind.DamageOverTime;
        if (!known || dot) roles[Role.DamageRate].Add(magnitude);
        if ((!known || !dot) && magnitude > 0) roles[Role.Percent].Add(magnitude * 100.0);
        if (known) AddRowNumbers(roles, statuses, statuses[status], aftermath);
    }

    /// <summary>
    /// D30 (M7-4), BUG-1330: a status row's own numbers beyond a blind's, each in a role of its own so the text's words tie it
    /// to its field: <c>damageBonus</c> x 100 (<see cref="Role.DamageBonus"/>), and the <c>onEnd</c> application's magnitude
    /// x 100 (<see cref="Role.AftermathPercent"/>; a damage over time's stays a damage per second) and duration
    /// (<see cref="Role.AftermathDuration"/>), its status's name added to <paramref name="aftermath"/>. The loader refuses an
    /// <c>onEnd</c> naming a row with one of its own, so the aftermath's own row is not read again.
    /// </summary>
    private static void AddRowNumbers(Dictionary<Role, List<double>> roles, IReadOnlyList<StatusDef> statuses, StatusDef s, List<string> aftermath)
    {
        if (s.DamageBonus > 0) roles[Role.DamageBonus].Add(Math.Round(s.DamageBonus * 100.0, 3));
        if (s.OnEndStatus < 0) return;
        bool known = s.OnEndStatus < statuses.Count;
        bool dot = known && statuses[s.OnEndStatus].Kind == StatusKind.DamageOverTime;
        if (dot) roles[Role.DamageRate].Add(s.OnEndMagnitude);
        else if (s.OnEndMagnitude > 0) roles[Role.AftermathPercent].Add(Math.Round(s.OnEndMagnitude * 100.0, 3));
        roles[Role.AftermathDuration].Add(Seconds(s.OnEndTicks));
        if (known && !aftermath.Contains(statuses[s.OnEndStatus].DisplayName)) aftermath.Add(statuses[s.OnEndStatus].DisplayName);
    }

    /// <summary>"N% more damage", "N% extra damage", "+N% damage": the number is a damage bonus (BUG-1330). Read on the text after the "%".</summary>
    private static readonly Regex DamageBonusAfter = new(@"^\s*(?:more|extra|bonus|additional|increased)\s+damage\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// A number in a description, with the unit word that may follow it ("12 seconds", "30%", "2 m"), a hyphen allowed before
    /// a time or distance word ("a 12-second storm", "a 6-metre circle": BUG-0440).
    /// </summary>
    private static readonly Regex DescriptionNumber = new(
        @"(?<![\w.])(?<n>\d+(?:\.\d+)?)(?:(?<pct>\s?%|\s?per ?cent\b)|[\s-]?(?<sec>s|secs?|seconds?)\b|[\s-]?(?<m>m|metres?|meters?)\b)?",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>"... damage a second" / "damage/s" right after a bare number: a damage-over-time rate ("dmg" too: BUG-0440).</summary>
    private static readonly Regex DamageRateAfter = new(@"^\s+(?:[a-z_]+\s+)?(?:damage|dmg)(?:/s\b|\s+(?:a|per|each|every)\s+second\b)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>"... damage" (or "dmg") right after a bare number ("120 siege damage").</summary>
    private static readonly Regex DamageAfter = new(@"^\s+(?:[a-z_]+\s+)?(?:damage|dmg)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private const RegexOptions Words = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    /// <summary>An optional " (5 damage a second)" / " (5 fire dmg/s)": a damage-rate phrase in parentheses, the words <see cref="DamageRateAfter"/> reads (BUG-1360).</summary>
    private const string ParenRate = @"(?:\s*\(\s*\d+(?:\.\d+)?\s+(?:[a-z_]+\s+)?(?:damage|dmg)(?:/s\b|\s+(?:a|per|each|every)\s+second\b)\s*\))?";

    /// <summary>
    /// "linger 1 s", "lingers for 1 s", "linger on a unit for 1 s": the linger word at most four words before the number,
    /// in the same phrase (punctuation ends the run of words). Four, not two, since BUG-0500.
    /// </summary>
    private static readonly Regex LingerBefore = new(@"\bling(?:er|ers|ering)\b(?:\s+[\w']+){0,4}\s*$", Words);

    /// <summary>
    /// "1 s after leaving", "1 second after a unit leaves": "after", up to three words, then the leaving verb; or the linger
    /// noun right after the number ("a 1 s linger", "a 1-second linger": BUG-0500).
    /// </summary>
    private static readonly Regex LingerAfter = new(@"^(?:\s*after\s+(?:[\w']+\s+){0,3}?(?:leaves|leave|leaving|left)\b|[\s-]*ling(?:er|ers|ering)\b)", Words);

    /// <summary>The role of a number followed by a duration word, from the words around it.</summary>
    private static Role DurationRole(string before, string after)
    {
        // "cooldown: 45 s" with a colon too (BUG-0440).
        if (Regex.IsMatch(after, @"^\s*(?:cooldown|recharge)", Words) || Regex.IsMatch(before, @"(?:\b(?:cooldown|recharge)s?(?:\s*:|\s+(?:of|is|in))?|\bevery)\s*$", Words))
            return Role.Cooldown;
        if (Regex.IsMatch(after, @"^\s*(?:to\s+)?cast", Words) || Regex.IsMatch(before, @"\bcast(?:s|ing)?(?:\s+(?:time|in|for|of|takes))*\s*$", Words))
            return Role.Cast;
        // A lingering duration is read from the number's own phrase only (BUG-0440), not from anywhere in its clause:
        // "for 12 seconds and its effects linger after it leaves" states the storm's own duration.
        if (LingerBefore.IsMatch(before) || LingerAfter.IsMatch(after)) return Role.Lingering;
        return Role.Duration;
    }

    /// <summary>
    /// Each number in <paramref name="description"/> against the data numbers of its role; a number with no role word must
    /// be one of the entry's numbers in any role. Problems name the entry, the number and the role.
    /// </summary>
    /// <remarks>
    /// BUG-1330: a status row's own numbers are read from their phrases only. "N% more damage" (or "+N% damage") is the damage
    /// bonus, in any entry, so a text promising one the data lacks fails. Where an <c>onEnd</c> is in play,
    /// "&lt;its status's name&gt; [by] N%" is the aftermath's magnitude and the "for N seconds" right after it (or right after
    /// the name) its duration. Each of those data numbers must be stated in its phrase; any other percentage or duration is
    /// read against the entry's other numbers, so "40% faster" can't borrow the damage bonus's 20.
    /// </remarks>
    private static void RoleProblems(string key, string description, Dictionary<Role, List<double>> roles, IReadOnlyList<string> aftermath,
        List<string> problems)
    {
        Regex? afterName = null, afterNamePct = null;
        if (aftermath.Count > 0)
        {
            string names = string.Join("|", aftermath.Select(Regex.Escape));
            afterName = new Regex($@"\b(?:{names})(?:\s+by)?\s*$", Words);
            // BUG-1360: a damage over time's rate may sit in parentheses between the name and "for" ("Burning (5 damage a
            // second) for 4 seconds"); the rate itself is still read on its own as a damage per second.
            afterNamePct = new Regex($@"\b(?:{names})(?:\s+by)?(?:\s+\d+(?:\.\d+)?\s?%)?{ParenRate}\s+for\s*$", Words);
        }
        var stated = new List<(Role Role, double Value)>();
        foreach (Match m in DescriptionNumber.Matches(description))
        {
            double n = double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
            string before = description[..m.Index];
            string after = description[(m.Index + m.Length)..];
            Role? role =
                m.Groups["pct"].Success ? PercentRole(before, after, afterName) :
                m.Groups["m"].Success ? Role.Distance :
                m.Groups["sec"].Success ? (afterNamePct != null && afterNamePct.IsMatch(before) ? Role.AftermathDuration : DurationRole(before, after)) :
                DamageRateAfter.IsMatch(after) ? Role.DamageRate :
                DamageAfter.IsMatch(after) ? Role.Damage :
                null;
            if (role is Role r)
            {
                stated.Add((r, n));
                List<double> want = roles[r];
                if (want.Any(v => Math.Abs(v - n) < 1e-3)) continue;
                string list = want.Count == 0 ? "none" : string.Join(", ", want.Select(v => FactionPage.Text(Math.Round(v, 4))));
                problems.Add($"{key} description: '{m.Value.Trim()}' reads as a {RoleText(r)}, but its data {RoleText(r)} is {list} ('{description}')");
            }
            else if (!roles.Values.Any(vs => vs.Any(v => Math.Abs(v - n) < 1e-3)))
                problems.Add($"{key} description: '{m.Value}' has no unit word and is none of its data numbers ('{description}')");
        }
        foreach (Role r in MustState)
            foreach (double v in roles[r].Distinct())
                if (!stated.Any(s => s.Role == r && Math.Abs(s.Value - v) < 1e-3))
                    problems.Add($"{key} description: data {RoleText(r)} {FactionPage.Text(Math.Round(v, 4))}, which the text does not state in its phrase ('{description}')");
    }

    /// <summary>A percentage's role: a damage bonus by its words after, the aftermath's magnitude after its status's name, else a magnitude.</summary>
    private static Role PercentRole(string before, string after, Regex? afterName)
    {
        if (DamageBonusAfter.IsMatch(after) || (before.EndsWith('+') && Regex.IsMatch(after, @"^\s*damage\b", Words))) return Role.DamageBonus;
        if (afterName != null && afterName.IsMatch(before)) return Role.AftermathPercent;
        return Role.Percent;
    }

    /// <summary>A Sandstorm whose zone hid nothing passes against a page that doesn't claim it (the claim is read both ways).</summary>
    [Fact]
    public void ANonBlockingZone_PassesAgainstAPageThatSaysSo()
    {
        var abilities = WithSandstorm(a => EditZone(a, e => e with { BlocksVision = false }));
        string[] lines = PageTables.FactionLines("whirlwind");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Sandstorm |", StringComparison.Ordinal));
        lines[row] = lines[row].Replace(" Enemies outside can't see into the storm.", "", StringComparison.Ordinal);

        Result r = Compare(Data, abilities, "whirlwind", lines);

        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
    }

    [Fact]
    public void Cusser_IsLoaded_AndStrictlyPinned()
    {
        AbilityDef cusser = Assert.Single(Data.Abilities, a => a.DisplayName == "Cusser");
        Assert.DoesNotContain("Cusser", PendingAbilities);
        Assert.Contains(cusser.Effects, e => e.Kind == AbilityEffectKind.Damage && e.Buildings && e.FriendlyFire > 0);
    }

    // ---- D-R36: the self / aura shape (teblor.md's Blood-oil Frenzy); since D28 the shipped Teblor ability itself ----

    /// <summary>
    /// D28: the shipped <c>blood_oil_frenzy</c> (<c>selfAura</c>, no range, 8 m, 0.5 s, 40 s, own units,
    /// <c>applyStatus frenzied</c>) against teblor.md's row, with <paramref name="editRow"/> applied to the page row and the
    /// loaded ability's range, affects and status magnitude / seconds replaced in memory by the arguments (their defaults are
    /// the page's), so one page cell or one data value changed alone reads red. Until D28 this ran on Telas Fire's slot,
    /// remade in memory, since no Teblor ability was loaded. D30: the status is the one the shipped ability applies (the
    /// Zealot's <c>frenzied</c> until D31, <c>teblor_frenzied</c> after), so the pin holds on either side of the landing.
    /// </summary>
    private static Result CompareFrenzy(Func<string, string>? editRow = null, float magnitude = 0.4f, double seconds = 10, float range = 0,
        AbilityAffects affects = AbilityAffects.OwnUnits)
    {
        string[] lines = PageTables.FactionLines("teblor");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Blood-oil Frenzy |", StringComparison.Ordinal));
        Assert.True(row >= 0, "teblor.md has no Blood-oil Frenzy row");
        if (editRow != null) lines[row] = editRow(lines[row]);
        int t = SimConstants.TicksPerSecond;
        ImmutableArray<AbilityDef> abilities = With("Blood-oil Frenzy", a => new AbilityDef
        {
            Id = a.Id, Key = a.Key, Faction = a.Faction, DisplayName = a.DisplayName, Description = a.Description,
            Kind = a.Kind, Range = range, Radius = a.Radius, CastTicks = a.CastTicks, CooldownTicks = a.CooldownTicks,
            DurationTicks = a.DurationTicks, Affects = affects,
            Effects = ImmutableArray.Create(new AbilityEffect
            {
                Kind = AbilityEffectKind.ApplyStatus, Status = a.Effects.Single(x => x.Kind == AbilityEffectKind.ApplyStatus).Status,
                Magnitude = magnitude, DurationTicks = (int)Math.Round(seconds * t),
            }),
        });
        return Compare(Data, abilities, "teblor", lines);
    }

    [Fact]
    public void TeblorsFrenzyRow_IsASelfAuraApplyingFrenzied()
    {
        Result r = CompareFrenzy();
        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
    }

    /// <summary>The self / aura pin reads each cell: one cell or one data value changed alone fails naming the column.</summary>
    [Theory]
    [InlineData("| Self / aura |", "| Target ground |", "'Blood-oil Frenzy' Kind:")]
    [InlineData("| Self / aura | — |", "| Self / aura | 8 |", "'Blood-oil Frenzy' Range:")]
    [InlineData("| 8 m |", "| 6 m |", "'Blood-oil Frenzy' Radius:")]
    [InlineData("| 0.5 s |", "| 1 s |", "'Blood-oil Frenzy' Cast:")]
    [InlineData("| 40 s | — |", "| 40 s | 10 s |", "'Blood-oil Frenzy' Duration:")]
    [InlineData("(+40% attack speed", "(+50% attack speed", "'Blood-oil Frenzy' Effect:")]
    [InlineData("for 10 s", "for 14 s", "'Blood-oil Frenzy' Effect:")]
    [InlineData("Own units", "Allied units", "'Blood-oil Frenzy' Effect affects:")]
    [InlineData("for 10 s", "for 10 s, then Blinded", "'Blood-oil Frenzy' Effect status:")]
    public void AMutatedFrenzyCell_FailsNamingTheColumn(string cell, string mutant, string want)
    {
        Result r = CompareFrenzy(row =>
        {
            Assert.Contains(cell, row, StringComparison.Ordinal);
            return row.Replace(cell, mutant, StringComparison.Ordinal);
        });
        Assert.True(r.Problems.Any(p => p.Contains(want, StringComparison.Ordinal)), $"no problem naming {want}\n" + string.Join("\n", r.Problems));
    }

    [Theory]
    [InlineData(0.5f, 10.0, "'Blood-oil Frenzy' Effect:")]
    [InlineData(0.4f, 14.0, "'Blood-oil Frenzy' Effect:")]
    public void AMutatedFrenzyInTheData_FailsTheTeblorRow(float magnitude, double seconds, string want)
    {
        Result r = CompareFrenzy(magnitude: magnitude, seconds: seconds);
        Assert.True(r.Problems.Any(p => p.Contains(want, StringComparison.Ordinal)), $"no problem naming {want}\n" + string.Join("\n", r.Problems));
    }

    /// <summary>A copy of <paramref name="a"/> with other effects and duration (AbilityDef has no <c>with</c>).</summary>
    private static AbilityDef Copy(AbilityDef a, ImmutableArray<AbilityEffect> effects, int durationTicks) => new()
    {
        Id = a.Id, Key = a.Key, Faction = a.Faction, DisplayName = a.DisplayName, Description = a.Description, Kind = a.Kind,
        Range = a.Range, Radius = a.Radius, CastTicks = a.CastTicks, CooldownTicks = a.CooldownTicks, DurationTicks = durationTicks,
        Affects = a.Affects, Effects = effects, HitsBuildings = effects.Any(e => e.Kind == AbilityEffectKind.Damage && e.Buildings),
    };

    /// <summary>The loaded abilities with the one named <paramref name="name"/> replaced by <paramref name="edit"/>'s copy.</summary>
    private static ImmutableArray<AbilityDef> With(string name, Func<AbilityDef, AbilityDef> edit)
    {
        AbilityDef a = Data.Abilities.Single(x => x.DisplayName == name);
        return Data.Abilities.SetItem(Data.Abilities.IndexOf(a), edit(a));
    }

    /// <summary>
    /// D10b criterion 1 (BUG-0350): one field of the Cusser's damage effect changed in memory fails naming the Cusser and the
    /// field, against the unchanged page.
    /// </summary>
    [Theory]
    [InlineData("amount")]
    [InlineData("type")]
    [InlineData("buildings")]
    [InlineData("friendlyFire")]
    [InlineData("friendlyFire0")]
    public void AMutatedCusserField_FailsNamingCusserAndTheField(string mutant)
    {
        int magic = Data.DamageTable.DamageTypeKeys.IndexOf("magic");
        var abilities = With("Cusser", a => Copy(a, a.Effects.Select(e => mutant switch
        {
            "amount" => e with { Amount = e.Amount + 1 },
            "type" => e with { DamageType = magic },
            "buildings" => e with { Buildings = false },
            "friendlyFire" => e with { FriendlyFire = 0.25f },
            _ => e with { FriendlyFire = 0 },
        }).ToImmutableArray(), a.DurationTicks));

        Result r = Compare(Data, abilities, "malazan", PageTables.FactionLines("malazan"));

        string field = mutant == "friendlyFire0" ? "friendlyFire" : mutant;
        Assert.True(r.Problems.Any(p => p.Contains("'Cusser'", StringComparison.Ordinal) && p.Contains("Effect " + field, StringComparison.Ordinal)),
            $"no problem naming 'Cusser' and '{field}':\n" + string.Join("\n", r.Problems));
    }

    /// <summary>D10b criterion 2: a Telas Fire that reached buildings would fail by name against "No effect on buildings".</summary>
    [Fact]
    public void ATelasFireThatHitBuildings_Fails()
    {
        // Telas Fire's effect is a status, so the buildings flag is set on a damage effect added beside it.
        var abilities = With("Telas Fire", a => Copy(a,
            a.Effects.Add(new AbilityEffect { Kind = AbilityEffectKind.Damage, DamageType = 0, Amount = 1, Status = -1, Buildings = true }), a.DurationTicks));

        Result r = Compare(Data, abilities, "malazan", PageTables.FactionLines("malazan"));

        Assert.Contains(r.Problems, p => p.Contains("'Telas Fire' Effect buildings", StringComparison.Ordinal));
    }

    /// <summary>D10b criterion 1: one Cusser page cell changed in memory fails naming the Cusser and the field.</summary>
    [Theory]
    [InlineData("Effect amount", "take 120 siege damage", "take 100 siege damage")]
    [InlineData("Effect type", "take 120 siege damage", "take 120 pierce damage")]
    [InlineData("Effect amount", "take 120 siege damage", "take heavy damage")]
    [InlineData("Effect buildings", "full damage to buildings", "No effect on buildings")]
    [InlineData("Effect buildings", "full damage to buildings", "half damage to buildings")]
    [InlineData("Effect friendlyFire", "friendly fire at 50%", "friendly fire at 25%")]
    [InlineData("Effect friendlyFire", ", friendly fire at 50%", "")]
    [InlineData("Effect friendlyFire", "friendly fire at 50%", "own units take 100%")]
    [InlineData("Effect affects", "Enemy units in the area", "Units in the area")]
    [InlineData("Range", "| 6 |", "| 7 |")]
    [InlineData("Radius", "| 3.5 m |", "| 3 m |")]
    [InlineData("Cast", "| 1.0 s |", "| 1.2 s |")]
    [InlineData("Cooldown", "| 45 s |", "| 30 s |")]
    [InlineData("Duration", "| 45 s | — |", "| 45 s | 2 s |")]
    [InlineData("Unit", "| Sapper |", "| Catapult |")]
    public void AMutatedCusserCell_FailsNamingCusserAndTheField(string column, string cell, string mutant)
    {
        string[] lines = PageTables.FactionLines("malazan");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Cusser |", StringComparison.Ordinal));
        Assert.True(row >= 0 && lines[row].Contains(cell, StringComparison.Ordinal), $"malazan.md's Cusser row has no '{cell}'");
        lines[row] = lines[row].Replace(cell, mutant, StringComparison.Ordinal);

        Result r = Compare(Data, Data.Abilities, "malazan", lines);

        Assert.True(r.Problems.Any(p => p.Contains("'Cusser' " + column, StringComparison.Ordinal)),
            $"no problem naming 'Cusser' {column}:\n" + string.Join("\n", r.Problems));
    }

    /// <summary>"own units take half" says the same as "friendly fire at 50%" (the QA focus on wording robustness).</summary>
    [Theory]
    [InlineData("friendly fire at 50%")]
    [InlineData("own units take half")]
    [InlineData("own units in the blast take half")]
    [InlineData("Own units take 50%")]
    [InlineData("friendly fire at 50 %")]
    public void TheCusserFriendlyFire_ReadsEitherWording(string wording)
    {
        string[] lines = PageTables.FactionLines("malazan");
        int row = Array.FindIndex(lines, l => l.StartsWith("| Cusser |", StringComparison.Ordinal));
        lines[row] = lines[row].Replace("friendly fire at 50%", wording, StringComparison.Ordinal);

        Result r = Compare(Data, Data.Abilities, "malazan", lines);

        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
    }

    /// <summary>BUG-0351: a data duration against the page's '—' reads as a value mismatch.</summary>
    [Fact]
    public void ADurationAgainstADash_ReadsAsAValueMismatch()
    {
        var abilities = With("Telas Fire", a => Copy(a, a.Effects, 6 * SimConstants.TicksPerSecond));

        Result r = Compare(Data, abilities, "malazan", PageTables.FactionLines("malazan"));

        Assert.Contains("malazan.md \"Abilities\" 'Telas Fire' Duration: page '—', data 6 s", r.Problems);
    }

    [Fact]
    public void EveryLoadedStatus_HasItsDocs02Row()
    {
        Result r = CompareStatuses(Data, Data.Statuses, Data.Abilities, FactionPage.DocTable(StatusDoc, "Status effects", level: 3));
        foreach (string line in r.Reports) _out.WriteLine(line);
        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
    }

    /// <summary>
    /// Compares the loaded <paramref name="statuses"/> to docs/02 "Status effects" <paramref name="rows"/>: each has a row
    /// whose Effect matches its kind, and each ability applying one is a Typical source. A pending status (or ability) that
    /// has landed goes to <c>Reports</c>, so the sim can ship it before the pin is written.
    /// </summary>
    public static Result CompareStatuses(GameData data, IReadOnlyList<StatusDef> statuses, IEnumerable<AbilityDef> abilities, string[][] rows,
        IReadOnlyCollection<string>? pendingStatuses = null)
    {
        IReadOnlyCollection<string> pendingNames = pendingStatuses ?? PendingStatuses;
        var r = new Result(new List<string>(), new List<string>());
        foreach (StatusDef s in statuses)
        {
            bool pending = pendingNames.Contains(s.DisplayName);
            List<string> sink = pending ? r.Reports : r.Problems;
            if (pending) r.Reports.Add($"status '{s.DisplayName}' has landed in statuses.json; drop it from PendingStatuses to pin it");
            string[]? row = rows.FirstOrDefault(c => c[0] == s.DisplayName);
            if (row == null) { sink.Add($"status '{s.Key}' ({s.DisplayName}): no docs/02 \"Status effects\" row"); continue; }
            if (s.Kind == StatusKind.Blind)
            {
                foreach ((string field, string problem) in BlindProblems(row[1], s))
                    sink.Add($"status '{s.Key}' ({s.DisplayName}) {field}: {problem}");
                continue;
            }
            string effect = s.Kind switch
            {
                StatusKind.DamageOverTime => $"Damage over time ({data.DamageTable.DamageTypeKeys[s.DamageType]})",
                StatusKind.Slow => "Movement speed × (1 - magnitude)",
                StatusKind.Frenzied => FrenziedEffect,
                StatusKind.Stealthed => StealthedEffect,
                StatusKind.Revealed => RevealedEffect,
                _ => "",
            };
            effect += RowRuleSuffix(data, statuses, s);
            if (row[1] != effect) sink.Add($"status '{s.Key}' Effect: docs/02 '{row[1]}', data {s.Kind} -> '{effect}'");
            // D12: a stealth status's description states its docs/02 rule in words (its numbers are rules.json's, not its own).
            foreach ((StatusKind kind, string claim, Regex says) in StealthClaims)
                if (s.Kind == kind && !says.IsMatch(s.Description))
                    sink.Add($"status '{s.Key}' ({s.DisplayName}) description: does not say '{claim}' (docs/02 '{row[1]}'): '{s.Description}'");
        }
        // D11: each unit passive that applies a status lists "<unit> passive" as one of its typical sources.
        foreach (UnitDef u in data.Units)
            foreach (UnitPassive p in u.Passives)
            {
                if (p.Status < 0 || p.Status >= statuses.Count) continue;
                string name = statuses[p.Status].DisplayName;
                string[]? row = rows.FirstOrDefault(c => c[0] == name);
                string source = u.DisplayName + " passive";
                if (row == null || row[2].Split(',').Select(x => x.Trim()).Contains(source)) continue;
                (pendingNames.Contains(name) ? r.Reports : r.Problems).Add($"status '{name}' Typical source '{row[2]}' does not list '{source}', which applies it");
            }
        // Each loaded ability that applies a status (directly or through a zone) is listed as one of its typical sources.
        foreach (AbilityDef a in abilities)
            foreach (int status in AppliedStatuses(a))
            {
                string name = statuses[status].DisplayName;
                string[]? row = rows.FirstOrDefault(c => c[0] == name);
                if (row == null || row[2].Split(',').Select(x => x.Trim()).Contains(a.DisplayName)) continue;
                List<string> sink = pendingNames.Contains(name) || PendingAbilities.Contains(a.DisplayName) ? r.Reports : r.Problems;
                sink.Add($"status '{name}' Typical source '{row[2]}' does not list '{a.DisplayName}', which applies it");
            }
        return r;
    }

    /// <summary>
    /// D30 (M7-4): what docs/02's Effect cell adds after its kind's rule for a status row's own fields, in this order:
    /// "; its own attacks deal +20% damage" (<c>damageBonus</c>) and "; when it ends: Slowed 20% for 4 s" (<c>onEnd</c>, the
    /// aftermath as an ability's Effect cell writes an applied status). Empty for a row without them (every shipped row).
    /// </summary>
    public static string RowRuleSuffix(GameData data, IReadOnlyList<StatusDef> statuses, StatusDef s)
    {
        string suffix = "";
        if (s.DamageBonus > 0) suffix += $"; its own attacks deal +{FactionPage.Text(Math.Round(s.DamageBonus * 100.0, 3))}% damage";
        if (s.OnEndStatus >= 0) suffix += "; when it ends: " + AppliedText(data, statuses, s.OnEndStatus, s.OnEndMagnitude, s.OnEndTicks);
        return suffix;
    }

    /// <summary>The status ids <paramref name="a"/> puts on units: its applyStatus effects' and its zones' statuses.</summary>
    private static IEnumerable<int> AppliedStatuses(AbilityDef a)
    {
        foreach (AbilityEffect e in a.Effects)
        {
            if (e.Kind == AbilityEffectKind.ApplyStatus) yield return e.Status;
            if (e.Kind == AbilityEffectKind.CreateZone && !e.ZoneStatuses.IsDefault)
                foreach (ZoneStatus z in e.ZoneStatuses) yield return z.Status;
        }
    }

    /// <summary>"Sight radius 2 m": docs/02's sight claim for a blind status.</summary>
    private static readonly Regex SightClaim = new(@"Sight radius (\d+(?:\.\d+)?) m", RegexOptions.CultureInvariant);

    /// <summary>"more than 3 m away": docs/02's reach claim for a blind status.</summary>
    private static readonly Regex ReachClaim = new(@"more than (\d+(?:\.\d+)?) m away", RegexOptions.CultureInvariant);

    /// <summary>
    /// D10c: a blind status's docs/02 Effect, "Sight radius &lt;sight&gt; m; can't acquire or attack targets more than
    /// &lt;reach&gt; m away", against <see cref="StatusDef.Sight"/> and <see cref="StatusDef.Reach"/>; each problem names the
    /// field (<c>sight</c>, <c>reach</c>), or <c>Effect</c> when the sentence around the numbers changed.
    /// </summary>
    private static IEnumerable<(string Field, string Problem)> BlindProblems(string effect, StatusDef s)
    {
        foreach ((string field, Regex claim, double value) in new[] { ("sight", SightClaim, (double)s.Sight), ("reach", ReachClaim, (double)s.Reach) })
        {
            Match m = claim.Match(effect);
            if (!m.Success) { yield return (field, $"docs/02 '{effect}' states no {field} (data {field} {FactionPage.Text(Math.Round(value, 4))} m)"); continue; }
            double page = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            if (Math.Abs(page - value) > 1e-4) yield return (field, $"docs/02 '{m.Value}', data {field} {FactionPage.Text(Math.Round(value, 4))} m");
        }
        // The words around the numbers are the rule itself (sight and acquire/attack): a reworded rule fails too.
        string shape = SightClaim.Replace(ReachClaim.Replace(effect, "more than # m away"), "Sight radius # m");
        const string Want = "Sight radius # m; can't acquire or attack targets more than # m away";
        if (shape != Want) yield return ("Effect", $"docs/02 '{effect}', data Blind -> '{Want.Replace("#", "<n>")}'");
    }

    /// <summary>
    /// D10b criterion 3, kept after Blinded's (D10c) and Frenzied's (D11) pins: a status landing while pending, of a kind
    /// this pin doesn't know (an in-memory Regenerating of kind 99, the <c>_ =&gt; ""</c> arm), reports and passes.
    /// </summary>
    [Fact]
    public void ALandedPendingStatus_PassesWithAReportLine()
    {
        var regen = new StatusDef { Id = Data.Statuses.Length, Key = "regenerating", DisplayName = "Regenerating", Description = "", Kind = (StatusKind)99 };
        var statuses = Data.Statuses.Add(regen);

        Result r = CompareStatuses(Data, statuses, Data.Abilities, FactionPage.DocTable(StatusDoc, "Status effects", level: 3));
        foreach (string line in r.Reports) _out.WriteLine(line);

        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
        Assert.Contains(r.Reports, l => l.Contains("Regenerating", StringComparison.Ordinal) && l.Contains("landed", StringComparison.Ordinal));
        Assert.Contains(r.Reports, l => l.Contains("regenerating", StringComparison.Ordinal) && l.Contains("Effect", StringComparison.Ordinal));
    }

    [Fact]
    public void Frenzied_IsLoaded_AndStrictlyPinned()
    {
        StatusDef frenzied = Assert.Single(Data.Statuses, s => s.DisplayName == "Frenzied");
        Assert.Equal(StatusKind.Frenzied, frenzied.Kind);
        Assert.DoesNotContain("Frenzied", PendingStatuses);
        // Its sources are passives, not abilities: the typical-source pin must see one, or it would pass vacuously.
        Assert.Contains(Data.Units, u => u.Passives.Any(p => p.Status == frenzied.Id));
    }

    /// <summary>D11 criterion 2: docs/02's Frenzied row changed in memory fails naming Frenzied (its Effect or its source).</summary>
    [Theory]
    [InlineData("Effect", "divided by 1 + the strength", "divided by the strength")]
    [InlineData("Effect", "the wind-up is unchanged", "the wind-up is shorter too")]
    [InlineData("Effect", "; only the strongest counts", "; frenzies add up")]
    [InlineData("Effect", "Attacks faster", "Attacks faster and harder")]
    [InlineData("Typical source", "Zealot passive", "Zealot ability")]
    public void AMutatedDocs02FrenziedRow_FailsNamingFrenzied(string field, string text, string mutant)
    {
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);
        string[] row = rows.Single(c => c[0] == "Frenzied");
        int cell = field == "Typical source" ? 2 : 1;
        Assert.True(row[cell].Contains(text, StringComparison.Ordinal), $"docs/02 Frenzied row has no '{text}'");
        row[cell] = row[cell].Replace(text, mutant, StringComparison.Ordinal);

        Result r = CompareStatuses(Data, Data.Statuses, Data.Abilities, rows);

        string want = field == "Typical source" ? "'Frenzied' Typical source" : "'frenzied' Effect:";
        Assert.True(r.Problems.Any(p => p.Contains(want, StringComparison.Ordinal)), $"no problem '{want}':\n" + string.Join("\n", r.Problems));
    }

    /// <summary>
    /// D11: the shipped Frenzied description is numberless (its strength is each source's), so any number written into it
    /// fails by name now that Frenzied is pinned: a status has no magnitude or duration of its own.
    /// </summary>
    [Theory]
    [InlineData("Attacks faster", "Attacks 50% faster")]
    [InlineData("Only the strongest frenzy counts.", "Only the strongest frenzy counts. Lasts 5 s.")]
    [InlineData("Attacks faster", "Attacks 2 times faster")]
    public void ANumberInTheFrenziedDescription_Fails(string text, string mutant)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription("frenzied", text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        Assert.Contains(problems, p => p.StartsWith("frenzied description", StringComparison.Ordinal));
    }

    /// <summary>D12 criterion 3: Stealthed and Revealed are loaded, out of the allowance, and their shipped texts pass the strict pins.</summary>
    [Fact]
    public void StealthedAndRevealed_AreLoaded_AndStrictlyPinned()
    {
        StatusDef stealthed = Assert.Single(Data.Statuses, s => s.DisplayName == "Stealthed");
        StatusDef revealed = Assert.Single(Data.Statuses, s => s.DisplayName == "Revealed");
        Assert.Equal((StatusKind.Stealthed, StatusKind.Revealed), (stealthed.Kind, revealed.Kind));
        Assert.DoesNotContain("Stealthed", PendingStatuses);
        Assert.DoesNotContain("Revealed", PendingStatuses);
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);
        Assert.Equal(StealthedEffect, rows.Single(c => c[0] == "Stealthed")[1]);
        Assert.Equal(RevealedEffect, rows.Single(c => c[0] == "Revealed")[1]);

        Result r = CompareStatuses(Data, Data.Statuses, Data.Abilities, rows);
        List<string> problems = DescriptionProblems(Data, Data.Abilities, Data.Statuses);

        Assert.True(r.Problems.Count == 0, string.Join("\n", r.Problems));
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.DoesNotContain(r.Reports, l => l.Contains("Stealthed", StringComparison.Ordinal) || l.Contains("Revealed", StringComparison.Ordinal));
    }

    /// <summary>D12 criterion 3: docs/02's Stealthed / Revealed row changed in memory fails naming the status's Effect.</summary>
    [Theory]
    [InlineData("Stealthed", "Invisible and untargetable", "Invisible")]
    [InlineData("Stealthed", "enemies without detection", "enemies without detection or proximity")]
    [InlineData("Stealthed", "untargetable to enemies", "untargetable to everyone")]
    [InlineData("Revealed", "Cannot be stealthed", "Can be stealthed")]
    [InlineData("Revealed", " (overrides Stealthed)", "")]
    public void AMutatedDocs02StealthRow_FailsNamingTheStatus(string name, string text, string mutant)
    {
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);
        string[] row = rows.Single(c => c[0] == name);
        Assert.True(row[1].Contains(text, StringComparison.Ordinal), $"docs/02 {name} row has no '{text}'");
        row[1] = row[1].Replace(text, mutant, StringComparison.Ordinal);

        Result r = CompareStatuses(Data, Data.Statuses, Data.Abilities, rows);

        string want = $"status '{name.ToLowerInvariant()}' Effect:";
        Assert.True(r.Problems.Any(p => p.StartsWith(want, StringComparison.Ordinal)), $"no problem '{want}':\n" + string.Join("\n", r.Problems));
    }

    /// <summary>
    /// D12 criterion 3: the shipped stealth descriptions are numberless (the 3 m and 3 s are rules.json's, docs/02 "Stealth and
    /// detection"), so a number written into one fails by name now that both are pinned, as does a rewording that drops the rule.
    /// </summary>
    [Theory]
    [InlineData("stealthed", "right beside it.", "within 3 m of it.", "stealthed description")]
    [InlineData("stealthed", "a detector near it", "a detector within 10 m", "stealthed description")]
    [InlineData("revealed", "for a short while.", "for 3 s.", "revealed description")]
    [InlineData("revealed", "Can't be stealthed while it lasts.", "Can't be stealthed for 3 seconds.", "revealed description")]
    public void ANumberInAStealthDescription_Fails(string key, string text, string mutant, string want)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription(key, text, mutant);

        List<string> problems = DescriptionProblems(Data, abilities, statuses);

        Assert.Contains(problems, p => p.StartsWith(want, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("stealthed", "Unseen by enemies, who can't target it", "Harder to hit, though enemies can still target it", "unseen by enemies")]
    [InlineData("stealthed", "who can't target it unless", "who see it only if", "untargetable")]
    [InlineData("stealthed", " unless they detect it: a detector near it, or any of their units right beside it.", ".", "unless detected")]
    [InlineData("revealed", "Can't be stealthed while it lasts.", "Shows up on the enemy's map.", "can't be stealthed")]
    public void AStealthDescriptionThatDropsItsRule_FailsNamingTheClaim(string key, string text, string mutant, string claim)
    {
        (ImmutableArray<AbilityDef> abilities, ImmutableArray<StatusDef> statuses) = WithDescription(key, text, mutant);

        Result r = CompareStatuses(Data, statuses, abilities, FactionPage.DocTable(StatusDoc, "Status effects", level: 3));

        string want = $"status '{key}' (";
        Assert.True(r.Problems.Any(p => p.StartsWith(want, StringComparison.Ordinal) && p.Contains($"does not say '{claim}'", StringComparison.Ordinal)),
            $"no problem '{want}... {claim}':\n" + string.Join("\n", r.Problems));
    }

    [Fact]
    public void Blinded_IsLoaded_AndStrictlyPinned()
    {
        StatusDef blinded = Assert.Single(Data.Statuses, s => s.DisplayName == "Blinded");
        Assert.Equal(StatusKind.Blind, blinded.Kind);
        Assert.DoesNotContain("Blinded", PendingStatuses);
    }

    /// <summary>D10c criterion 2: docs/02's Blinded row changed in memory fails naming Blinded and the field.</summary>
    [Theory]
    [InlineData("sight", "Sight radius 2 m", "Sight radius 3 m")]
    [InlineData("sight", "Sight radius 2 m", "Sight radius 1.5 m")]
    [InlineData("sight", "Sight radius 2 m", "Sight reduced")]
    [InlineData("reach", "more than 3 m away", "more than 4 m away")]
    [InlineData("reach", "more than 3 m away", "more than 2 m away")]
    [InlineData("Effect", "can't acquire or attack", "can't attack")]
    public void AMutatedDocs02BlindedRow_FailsNamingBlindedAndTheField(string field, string text, string mutant)
    {
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);
        string[] row = rows.Single(c => c[0] == "Blinded");
        Assert.True(row[1].Contains(text, StringComparison.Ordinal), $"docs/02 Blinded row has no '{text}'");
        row[1] = row[1].Replace(text, mutant, StringComparison.Ordinal);

        Result r = CompareStatuses(Data, Data.Statuses, Data.Abilities, rows);

        Assert.True(r.Problems.Any(p => p.Contains("(Blinded) " + field + ":", StringComparison.Ordinal)),
            $"no problem naming Blinded {field}:\n" + string.Join("\n", r.Problems));
    }

    /// <summary>D10c criterion 2, the data side: Blinded's <c>sight</c> / <c>reach</c> changed in memory fails by name.</summary>
    [Theory]
    [InlineData("sight", 3f, 3f)]
    [InlineData("sight", 1f, 3f)]
    [InlineData("reach", 2f, 4f)]
    [InlineData("reach", 2f, 2.5f)]
    public void AMutatedBlindedField_FailsNamingBlindedAndTheField(string field, float sight, float reach)
    {
        StatusDef b = Data.Statuses.Single(s => s.Key == "blinded");
        var statuses = Data.Statuses.SetItem(b.Id, new StatusDef
        {
            Id = b.Id, Key = b.Key, DisplayName = b.DisplayName, Description = b.Description, Kind = b.Kind, DamageType = b.DamageType,
            Sight = sight, Reach = reach,
        });

        Result r = CompareStatuses(Data, statuses, Data.Abilities, FactionPage.DocTable(StatusDoc, "Status effects", level: 3));

        Assert.True(r.Problems.Any(p => p.Contains("(Blinded) " + field + ":", StringComparison.Ordinal)),
            $"no problem naming Blinded {field}:\n" + string.Join("\n", r.Problems));
    }

    [Fact]
    public void ASandstormMissingFromATypicalSource_Fails()
    {
        // Sandstorm applies Blinded and Slowed only through its zone: the typical-source check must see zone statuses.
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);
        string[] row = rows.Single(c => c[0] == "Blinded");
        row[2] = row[2].Replace("Sandstorm, ", "", StringComparison.Ordinal);

        Result r = CompareStatuses(Data, Data.Statuses, Data.Abilities, rows);

        Assert.Contains(r.Problems, p => p.Contains("'Blinded' Typical source", StringComparison.Ordinal) && p.Contains("'Sandstorm'", StringComparison.Ordinal));
    }

    [Fact]
    public void ALoadedStatusWithAWrongKind_Fails()
    {
        StatusDef burning = Data.Statuses.Single(s => s.Key == "burning");
        var statuses = Data.Statuses.SetItem(burning.Id, new StatusDef { Id = burning.Id, Key = "burning", DisplayName = "Burning", Description = "", Kind = StatusKind.Slow });

        Result r = CompareStatuses(Data, statuses, Data.Abilities, FactionPage.DocTable(StatusDoc, "Status effects", level: 3));

        Assert.Contains(r.Problems, p => p.Contains("burning", StringComparison.Ordinal) && p.Contains("Effect", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryDocs02StatusRow_IsLoadedOrPending()
    {
        string[][] rows = FactionPage.DocTable(StatusDoc, "Status effects", level: 3);
        var loaded = Data.Statuses.Select(s => s.DisplayName).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Burning", loaded);
        Assert.Contains("Slowed", loaded);
        var problems = new List<string>();
        foreach (string[] row in rows)
        {
            if (loaded.Contains(row[0]))
            {
                if (PendingStatuses.Contains(row[0])) _out.WriteLine($"status '{row[0]}' has landed in statuses.json; drop it from PendingStatuses");
                continue;
            }
            if (!PendingStatuses.Contains(row[0])) problems.Add($"docs/02 \"Status effects\" row '{row[0]}' is neither in statuses.json nor pending");
        }
        foreach (string name in PendingStatuses)
            if (!rows.Any(c => c[0] == name)) problems.Add($"pending status '{name}' has no docs/02 row; drop it from the allowance");
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    /// <summary>
    /// Compares <paramref name="faction"/>'s "Abilities" table in <paramref name="lines"/> to its loaded
    /// <paramref name="abilities"/>, both ways. A pending ability's differences go to <c>Reports</c>, every other one to
    /// <c>Problems</c>. <paramref name="pendingAbilities"/> stands in for <see cref="PendingAbilities"/> (tests of the allowance itself).
    /// The statuses the abilities apply are resolved through <paramref name="statuses"/> (default the loaded ones), as in
    /// <see cref="CompareStatuses"/>, so an in-memory ability may apply an in-memory status.
    /// </summary>
    public static Result Compare(GameData data, IEnumerable<AbilityDef> abilities, string faction, string[] lines,
        IReadOnlyCollection<string>? pendingAbilities = null, IReadOnlyList<StatusDef>? statuses = null)
    {
        IReadOnlyCollection<string> pendingNames = pendingAbilities ?? PendingAbilities;
        IReadOnlyList<StatusDef> statusList = statuses ?? data.Statuses;
        var r = new Result(new List<string>(), new List<string>());
        string where = $"{faction}.md \"Abilities\"";
        (string[] header, List<string[]> rows) = PageTables.NamedTable(lines, "Abilities", faction + ".md");
        int Col(string name) => Array.IndexOf(header, name);
        foreach (string name in PageTables.Cells(Header))
            if (Col(name) < 0) r.Problems.Add($"{where}: no '{name}' column, rows not checked");
        if (r.Problems.Count > 0) return r;

        int factionId = data.FindFaction(faction);
        var loaded = new HashSet<string>(StringComparer.Ordinal);
        foreach (AbilityDef a in abilities)
        {
            if (a.Faction != factionId) continue;
            loaded.Add(a.DisplayName);
            bool pending = pendingNames.Contains(a.DisplayName);
            List<string> sink = pending ? r.Reports : r.Problems;
            if (pending) r.Reports.Add($"{where} '{a.DisplayName}' has landed in abilities.json; drop it from PendingAbilities to pin it");
            string[]? row = rows.FirstOrDefault(c => c[Col("Ability")] == a.DisplayName);
            if (row == null)
            {
                sink.Add($"{where} '{a.DisplayName}' Ability: no row for loaded ability '{a.Key}'");
                continue;
            }
            foreach ((string column, string problem) in CellProblems(data, statusList, a, name => row[Col(name)]))
                sink.Add($"{where} '{a.DisplayName}' {column}: {problem}");
        }
        foreach (string[] row in rows)
        {
            string name = row[Col("Ability")];
            if (loaded.Contains(name)) continue;
            if (pendingNames.Contains(name)) r.Reports.Add($"{where} '{name}' is pending: no abilities.json entry yet");
            else r.Problems.Add($"{where} '{name}' Ability: row has no abilities.json entry and is not pending");
        }
        return r;
    }

    private static IEnumerable<(string Column, string Problem)> CellProblems(GameData data, IReadOnlyList<StatusDef> statuses, AbilityDef a, Func<string, string> cell)
    {
        string[] units = data.Units.Where(u => u.Abilities.Contains(a.Id)).Select(u => u.DisplayName).ToArray();
        string unitText = string.Join(", ", units);
        if (cell("Unit") != unitText) yield return ("Unit", $"page '{cell("Unit")}', data '{unitText}' (units listing '{a.Key}')");

        // "Target ground (zone)": the parenthetical names the effect, the kind is the words before it.
        string kind = cell("Kind");
        int paren = kind.IndexOf(" (", StringComparison.Ordinal);
        if (paren >= 0) kind = kind[..paren];
        string kindText = a.Kind switch
        {
            AbilityKind.TargetGround => "Target ground",
            AbilityKind.SelfAura => "Self / aura", // D-R36: docs/02 "Ability system"'s words, as teblor.md writes Blood-oil Frenzy
            _ => a.Kind.ToString(),
        };
        if (kind != kindText) yield return ("Kind", $"page '{cell("Kind")}', data '{kindText}'");

        // D-R36: a self / aura or summon ability has no range (the loader refuses one); the page writes "—".
        bool rangeless = a.Kind != AbilityKind.TargetGround && a.Range == 0;
        if (rangeless && cell("Range") != "—") yield return ("Range", $"page '{cell("Range")}', data has no range ({kindText}; write '—')");
        // BUG-1450: a summon whose effects are all spawns has no radius either (the loader refuses one: BUG-0452), so '—' is
        // its Radius as it is a rangeless kind's Range. Any other ability with '—' for Radius is still read against its data.
        bool radiusless = a.Kind == AbilityKind.Summon && a.Radius == 0 && a.Effects.Length > 0
            && a.Effects.All(e => e.Kind == AbilityEffectKind.Spawn);
        bool radiusDash = radiusless && cell("Radius") == "—";
        foreach ((string column, string suffix, double value) in new[]
        {
            ("Range", "", rangeless ? double.NaN : a.Range),
            ("Radius", " m", radiusDash ? double.NaN : a.Radius),
            ("Cast", " s", Seconds(a.CastTicks)),
            ("Cooldown", " s", Seconds(a.CooldownTicks)),
        })
        {
            if (double.IsNaN(value)) continue; // checked above, or a spawn-only summon's '—' Radius
            string? problem = NumberProblem(cell(column), suffix, value);
            if (problem != null) yield return (column, problem);
        }

        string duration = cell("Duration");
        if (a.DurationTicks == 0)
        {
            if (duration != "—") yield return ("Duration", $"page '{duration}', data has no duration (write '—')");
        }
        else
        {
            string? problem = NumberProblem(duration, " s", Seconds(a.DurationTicks));
            if (problem != null) yield return ("Duration", problem);
        }

        foreach ((string column, string problem) in EffectProblems(data, statuses, a, cell("Effect")))
            yield return (column, problem);
    }

    /// <summary>"120 siege damage": a damage claim (not "10 magic damage/s", which is a damage-over-time status's text).</summary>
    private static readonly Regex DamageClaim = new(@"(\d+(?:\.\d+)?) ([a-z_]+) damage(?!/s)", RegexOptions.CultureInvariant);

    /// <summary>"friendly fire at 50%" or "own units take half" / "own units in the blast take 25%": the friendly-fire fraction.</summary>
    private static readonly Regex FriendlyFireClaim = new(
        @"friendly fire at (?<p>\d+(?:\.\d+)?) ?%|own units (?:[a-z ]*? )?take (?:(?<half>half)|(?<p>\d+(?:\.\d+)?) ?%)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// The Effect cell against the effects (BUG-0350): who it lands on (<c>affects</c>), each damage effect's
    /// "&lt;amount&gt; &lt;type&gt; damage", buildings ("full damage to buildings" / "No effect on buildings"), the
    /// friendly-fire fraction, and each status's text. Each problem's column names the data field it disagrees with
    /// (<c>Effect amount</c>, <c>Effect type</c>, <c>Effect buildings</c>, <c>Effect friendlyFire</c>, ...).
    /// </summary>
    private static IEnumerable<(string Column, string Problem)> EffectProblems(GameData data, IReadOnlyList<StatusDef> statuses, AbilityDef a, string effect)
    {
        bool Says(string text) => effect.Contains(text, StringComparison.OrdinalIgnoreCase);

        // Who: the phrase may sit anywhere in the cell ("Enemy units in the area take ..."); an enemy-only ability must not
        // read as one on your own units, and the reverse.
        string? whoProblem = a.Affects switch
        {
            AbilityAffects.EnemyUnits when !Says("enemy units") => "does not say 'enemy units'",
            AbilityAffects.OwnUnits when !Says("own units") => "does not say 'own units'",
            AbilityAffects.OwnUnits when Says("enemy units") => "says 'enemy units'",
            AbilityAffects.AllUnits when !Says("friendly fire") => "does not say 'friendly fire'",
            _ => null,
        };
        if (whoProblem != null) yield return ("Effect affects", $"'{effect}' {whoProblem} (data affects {a.Affects})");

        // Damage effects, both ways (BUG-0380): each damage effect consumes one "<amount> <type> damage" claim, an exact match
        // first, then a near miss (same type, else same amount, else any) whose differing field is named; every claim left
        // unconsumed is a promise the data doesn't keep.
        var claims = new List<(double Amount, string Type, string Text)>();
        foreach (Match m in DamageClaim.Matches(effect))
            claims.Add((double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Value, m.Value));
        var used = new bool[claims.Count];
        int Unused(Func<(double Amount, string Type, string Text), bool> match)
        {
            for (int i = 0; i < claims.Count; i++) if (!used[i] && match(claims[i])) return i;
            return -1;
        }
        var unmatched = new List<(int Amount, string Type)>();
        foreach (AbilityEffect e in a.Effects)
        {
            if (e.Kind != AbilityEffectKind.Damage) continue;
            string type = data.DamageTable.DamageTypeKeys[e.DamageType];
            int exact = Unused(c => c.Amount == e.Amount && c.Type == type);
            if (exact >= 0) used[exact] = true;
            else unmatched.Add((e.Amount, type));
        }
        foreach ((int amount, string type) in unmatched)
        {
            string want = $"{amount} {type} damage";
            int near = Unused(c => c.Type == type);
            if (near < 0) near = Unused(c => c.Amount == amount);
            if (near < 0) near = Unused(_ => true);
            if (near < 0)
            {
                yield return ("Effect amount", $"'{effect}' does not say '{want}' (data amount {amount}, type {type})");
                continue;
            }
            used[near] = true;
            if (claims[near].Amount != amount) yield return ("Effect amount", $"page '{claims[near].Text}', data amount {amount} ('{want}')");
            if (claims[near].Type != type) yield return ("Effect type", $"page '{claims[near].Text}', data type '{type}' ('{want}')");
        }
        for (int i = 0; i < claims.Count; i++)
            if (!used[i]) yield return ("Effect amount", $"page says '{claims[i].Text}', which no data damage effect matches");

        // Buildings: only a damage effect with "buildings": true reaches them; the page says which.
        bool hits = a.Effects.Any(e => e.Kind == AbilityEffectKind.Damage && e.Buildings);
        bool saysFull = Says("full damage to buildings"), saysNone = Says("No effect on buildings");
        if (hits && !saysFull) yield return ("Effect buildings", $"'{effect}' does not say 'full damage to buildings' (data buildings true)");
        if (hits && saysNone) yield return ("Effect buildings", $"'{effect}' says 'No effect on buildings', data buildings true");
        if (!hits && !saysNone) yield return ("Effect buildings", $"'{effect}' does not say 'No effect on buildings' (data buildings false)");
        if (!hits && saysFull) yield return ("Effect buildings", $"'{effect}' says 'full damage to buildings', data buildings false");

        // Friendly fire: the fraction of the hit the caster's own units take, as a percentage ("half" is 50%).
        double ff = a.Effects.Where(e => e.Kind == AbilityEffectKind.Damage).Select(e => (double)e.FriendlyFire).DefaultIfEmpty(0).Max();
        double wantPct = Math.Round(ff * 100.0, 3);
        var ffClaims = new List<(double Pct, string Text)>();
        foreach (Match m in FriendlyFireClaim.Matches(effect))
            ffClaims.Add((m.Groups["half"].Success ? 50 : double.Parse(m.Groups["p"].Value, CultureInfo.InvariantCulture), m.Value));
        if (ff > 0 && ffClaims.Count == 0)
            yield return ("Effect friendlyFire", $"'{effect}' does not say 'friendly fire at {FactionPage.Text(wantPct)}%' (data friendlyFire {FactionPage.Text(ff)})");
        foreach ((double pct, string text) in ffClaims)
            if (Math.Abs(pct - wantPct) > 1e-3)
                yield return ("Effect friendlyFire", $"page '{text}', data friendlyFire {FactionPage.Text(Math.Round(ff, 4))} ({FactionPage.Text(wantPct)}%)");

        foreach (AbilityEffect e in a.Effects)
        {
            if (e.Kind == AbilityEffectKind.Damage || e.Kind == AbilityEffectKind.CreateZone) continue;
            string want = e.Kind == AbilityEffectKind.ApplyStatus ? StatusText(data, statuses, e) : e.Kind.ToString();
            if (!effect.Contains(want, StringComparison.Ordinal)) yield return ("Effect", $"'{effect}' does not say '{want}' ({e.Kind})");
            // D30 (M7-4): an applied status with an aftermath says it, as an applied status reads ("Slowed 20% for 4 s").
            if (e.Kind != AbilityEffectKind.ApplyStatus || statuses[e.Status].OnEndStatus < 0) continue;
            StatusDef s = statuses[e.Status];
            string after = AppliedText(data, statuses, s.OnEndStatus, s.OnEndMagnitude, s.OnEndTicks);
            if (!effect.Contains(after, StringComparison.Ordinal))
                yield return ("Effect onEnd", $"'{effect}' does not say '{after}' (data '{s.Key}' onEnd {statuses[s.OnEndStatus].Key} {FactionPage.Text(Math.Round(s.OnEndMagnitude, 4))} for {FactionPage.Text(Seconds(s.OnEndTicks))} s)");
        }

        // Zones (D10c): the statuses a createZone effect applies, by name and magnitude, and whether it hides its inside.
        // The Duration column (the zone's lifetime, the ability's duration) is checked with the other numbers above.
        bool blocks = false;
        foreach (AbilityEffect e in a.Effects)
        {
            if (e.Kind != AbilityEffectKind.CreateZone) continue;
            blocks |= e.BlocksVision;
            if (e.ZoneStatuses.IsDefault) continue;
            foreach (ZoneStatus z in e.ZoneStatuses)
                foreach ((string column, string problem) in ZoneStatusProblems(data, statuses, z, effect))
                    yield return (column, problem);
        }
        Match blockClaim = BlocksVisionClaim.Match(effect);
        if (blocks && !blockClaim.Success)
            yield return ("Effect blocksVision", $"'{effect}' does not say enemies outside can't see in (data blocksVision true)");
        if (!blocks && blockClaim.Success)
            yield return ("Effect blocksVision", $"page '{blockClaim.Value}', data blocksVision false");

        // The reverse: a status the cell names that no effect applies is a promise the data doesn't keep.
        var applied = AppliedStatuses(a).ToHashSet();
        // D30: an applied status's aftermath is applied too (by the status row, when it ends).
        foreach (int id in applied.ToArray())
            if (id >= 0 && id < statuses.Count && statuses[id].OnEndStatus >= 0) applied.Add(statuses[id].OnEndStatus);
        foreach (StatusDef s in statuses)
            if (!applied.Contains(s.Id) && SaysStatus(effect, s.DisplayName))
                yield return ("Effect status", $"'{effect}' names '{s.DisplayName}', which no data effect applies");
    }

    /// <summary>"can't see into the storm" / "cannot see in": the page's claim that a zone hides what is inside it.</summary>
    private static readonly Regex BlocksVisionClaim = new(@"can(?:'|’|no)t see in(?:to)?\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Whether <paramref name="effect"/> names the status <paramref name="name"/> as a whole word (status names are capitalized).</summary>
    private static bool SaysStatus(string effect, string name) =>
        Regex.IsMatch(effect, @"\b" + Regex.Escape(name) + @"\b", RegexOptions.CultureInvariant);

    /// <summary>
    /// One zone status against the Effect cell: its name (<c>Effect status</c>), and its magnitude (<c>Effect magnitude</c>):
    /// a slow as "Slowed 30%" (or "Slowed by 30%"), a damage over time as "Burning: 10 magic damage/s". A blind has no magnitude.
    /// The status's own duration (how long it lingers after a unit leaves) is data only: the page doesn't state it.
    /// </summary>
    private static IEnumerable<(string Column, string Problem)> ZoneStatusProblems(GameData data, IReadOnlyList<StatusDef> statuses, ZoneStatus z, string effect)
    {
        StatusDef s = statuses[z.Status];
        if (!SaysStatus(effect, s.DisplayName))
        {
            yield return ("Effect status", $"'{effect}' does not name '{s.DisplayName}' (data zone status '{s.Key}')");
            yield break;
        }
        if (s.Kind == StatusKind.Slow)
        {
            double wantPct = Math.Round(z.Magnitude * 100.0, 3);
            Match m = Regex.Match(effect, Regex.Escape(s.DisplayName) + @" (?:by )?(\d+(?:\.\d+)?) ?%", RegexOptions.CultureInvariant);
            if (!m.Success)
                yield return ("Effect magnitude", $"'{effect}' does not say '{s.DisplayName} {FactionPage.Text(wantPct)}%' (data magnitude {FactionPage.Text(Math.Round(z.Magnitude, 4))})");
            else if (Math.Abs(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - wantPct) > 1e-3)
                yield return ("Effect magnitude", $"page '{m.Value}', data magnitude {FactionPage.Text(Math.Round(z.Magnitude, 4))} ({FactionPage.Text(wantPct)}%)");
        }
        else if (s.Kind == StatusKind.DamageOverTime)
        {
            string want = $"{s.DisplayName}: {FactionPage.Text(z.Magnitude)} {data.DamageTable.DamageTypeKeys[s.DamageType]} damage/s";
            if (!effect.Contains(want, StringComparison.Ordinal))
                yield return ("Effect magnitude", $"'{effect}' does not say '{want}' (data magnitude {FactionPage.Text(z.Magnitude)})");
        }
    }

    private static string StatusText(GameData data, IReadOnlyList<StatusDef> statuses, AbilityEffect e)
    {
        StatusDef s = statuses[e.Status];
        return s.Kind switch
        {
            StatusKind.DamageOverTime =>
                $"{s.DisplayName}: {FactionPage.Text(e.Magnitude)} {data.DamageTable.DamageTypeKeys[s.DamageType]} damage/s for {FactionPage.Text(Seconds(e.DurationTicks))} s",
            StatusKind.Slow => $"{s.DisplayName} {FactionPage.Text(Math.Round(e.Magnitude * 100.0, 3))}%",
            // D-R36 (Blood-oil Frenzy, the first ability to apply it): the attack-speed share and how long it lasts; D30
            // (M7-4): a row's damage bonus after the share, "(+40% attack speed, +20% damage)".
            StatusKind.Frenzied =>
                $"{s.DisplayName} (+{FactionPage.Text(Math.Round(e.Magnitude * 100.0, 3))}% attack speed"
                + (s.DamageBonus > 0 ? $", +{FactionPage.Text(Math.Round(s.DamageBonus * 100.0, 3))}% damage" : "")
                + $") for {FactionPage.Text(Seconds(e.DurationTicks))} s",
            _ => s.DisplayName,
        };
    }

    /// <summary>
    /// D30 (M7-4): one application of <paramref name="status"/> as a page states it, with its duration: "Slowed 20% for 4 s",
    /// "Burning: 10 magic damage/s for 4 s", a frenzied "Frenzied (+40% attack speed) for 4 s", any other kind its name and
    /// "for N s". A status row's <c>onEnd</c> reads this way in an ability's Effect cell and in docs/02.
    /// </summary>
    public static string AppliedText(GameData data, IReadOnlyList<StatusDef> statuses, int status, float magnitude, int ticks)
    {
        StatusDef s = statuses[status];
        string text = StatusText(data, statuses, new AbilityEffect { Kind = AbilityEffectKind.ApplyStatus, Status = status, Magnitude = magnitude, DurationTicks = ticks, DamageType = -1 });
        return s.Kind is StatusKind.DamageOverTime or StatusKind.Frenzied ? text : $"{text} for {FactionPage.Text(Seconds(ticks))} s";
    }

    private static string? NumberProblem(string text, string suffix, double value)
    {
        string number = text;
        if (suffix.Length > 0)
        {
            // BUG-0351: '—' (no value) against a data value is a value mismatch, not a missing unit.
            if (text == "—") return $"page '—', data {FactionPage.Text(Math.Round(value, 4))}{suffix}";
            if (!text.EndsWith(suffix, StringComparison.Ordinal)) return $"page '{text}' lacks the unit '{suffix.Trim()}', data {FactionPage.Text(Math.Round(value, 4))}{suffix}";
            number = text[..^suffix.Length];
        }
        if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double page)) return $"page '{text}' is not a number";
        return Math.Abs(page - value) < 1e-4 ? null : $"page '{text}', data {FactionPage.Text(Math.Round(value, 4))}{suffix}";
    }

    private static double Seconds(int ticks) => ticks / (double)SimConstants.TicksPerSecond;
}
