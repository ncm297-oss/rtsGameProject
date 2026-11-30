using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Rts.Sim.Data;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// Content (D3): each faction's shipped <c>techs.json</c> holds exactly its faction upgrade, with the cost, time, place,
/// requirement and effects of its page's "Faction upgrade" line and docs/02 "Forge upgrades" ("Faction upgrade" row:
/// Age II, 200 G / 150 W, 45 s). The table below is typed from the docs; B and C read the pages themselves, and D
/// checks the player-facing description states every effect with its number.
/// </summary>
public class TechContentTests
{
    /// <summary>The data's factions, in data order (D-R36): a new faction's upgrade is pinned the session it lands.</summary>
    private static string[] Factions => ContentFactions.Keys;

    /// <summary>The page "Techs" table's header, read by position in <see cref="C_ThePagesTechsTable_MatchesTheData"/>.</summary>
    public static readonly string[] TechColumns = { "Id", "Name", "Researched at", "Cost (G/W)", "Time (s)", "Requires", "Effects" };

    // docs/factions/<id>.md "Faction upgrade": effects as the file writes them (stat, amount in data units: seconds for
    // abilityCooldown, meters for range, whole points otherwise, the one unit it applies to).
    private static readonly Dictionary<string, (string Id, string Name, int Gold, int Wood, int Seconds, string[] Requires, (string Stat, double Amount, string Unit)[] Effects)> Upgrade = new()
    {
        ["malazan"] = ("moranth_supply", "Moranth Supply", 200, 150, 45, new[] { "age_ii" },
            new[] { ("abilityCooldown", -15.0, "malazan_sapper"), ("range", 4.0, "malazan_catapult") }),
        ["whirlwind"] = ("dryjhnas_prophecy", "Dryjhna's Prophecy", 200, 150, 45, new[] { "age_ii" },
            new[] { ("hp", 20.0, "whirlwind_zealot"), ("abilityCooldown", -15.0, "whirlwind_priest") }),
        ["teblor"] = ("teblor_blood_oil_anointing", "Blood-oil Anointing", 200, 150, 45, new[] { "age_ii" },
            new[] { ("armor", 2.0, "teblor_warrior"), ("armor", 2.0, "teblor_destrier_rider") }),
        // D44: no stat effect; the grant is Summon Wraiths' requires (G7), read by Grants.
        ["shadow"] = ("shadow_wraith_binding", "Wraith-binding", 200, 150, 45, new[] { "age_ii" }, Array.Empty<(string, double, string)>()),
    };

    /// <summary>
    /// D30: effects the page states whose rows land later (the page marks them "the row lands with D31";
    /// <see cref="RuleRowClaims"/> holds that note to the data both ways). A accepts the faction's tech with all of them
    /// appended to <see cref="Upgrade"/>'s effects, or with none; at the landing they move into <see cref="Upgrade"/>.
    /// </summary>
    private static readonly Dictionary<string, (string Stat, double Amount, string Target)[]> Landing = new()
    {
        ["teblor"] = new[] { ("statusDuration", 4.0, "teblor_frenzied") },
    };

    /// <summary>The shipped data, or a <see cref="ContentScope"/>'s copy (D30).</summary>
    private static GameData Data => ContentScope.Data;

    private static JsonArray FileList(string faction) =>
        JsonNode.Parse(ContentScope.ReadDataFile($"factions/{faction}/techs.json"))!["techs"]!.AsArray();

    private static TechDef[] FactionTechs(string faction)
    {
        int f = Data.FindFaction(faction);
        return Data.Techs.Where(t => t.Faction == f).ToArray();
    }

    private static string ForgeName(string faction)
    {
        int f = Data.FindFaction(faction);
        return Data.Buildings.Single(b => b.Faction == f && b.Slot == BuildingSlot.Forge).DisplayName;
    }

    private static string Signed(double v) => v.ToString("+0.##;-0.##", CultureInfo.InvariantCulture);

    private static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The page's "Abilities" row of the unit: (ability name, base cooldown in seconds).</summary>
    private static (string Ability, double Cooldown) Ability(string faction, string unitName)
    {
        // Ability | Unit | Kind | Range | Radius | Cast | Cooldown | ...
        string[] row = FactionPage.Table(faction, "Abilities").Single(c => c[1] == unitName);
        Assert.EndsWith(" s", row[6]);
        return (row[0], FactionPage.Num(row[6][..^2]));
    }

    /// <summary>
    /// How the pages write one effect, without the unit: "Cusser cooldown 45 → 30 s", "range +4 m", "+20 HP", and (D30) a
    /// <c>statusDuration</c> "duration +4 s" after the status's name.
    /// </summary>
    private static string PagePhrase(string faction, TechEffect e, string unitName, out string ability)
    {
        ability = "";
        switch (e.Stat)
        {
            case TechStat.StatusDuration: return $"duration {Signed(e.Amount / SimConstants.TicksPerSecond)} s";
            case TechStat.AbilityCooldown:
                (ability, double cd) = Ability(faction, unitName);
                return $"{ability} cooldown {Num(cd)} → {Num(cd + e.Amount / SimConstants.TicksPerSecond)} s";
            case TechStat.Range: return $"range {Signed(e.Amount)} m";
            case TechStat.Hp: return $"{Signed(e.Amount)} HP";
            case TechStat.Attack: return $"{Signed(e.Amount)} attack";
            default: return $"{Signed(e.Amount)} armor";
        }
    }

    /// <summary>How a description states one effect's number: "from 45 to 30 s", "+4 m", "+20 HP", (D30) "4 s longer".</summary>
    private static string DescriptionPhrase(string faction, TechEffect e, string unitName)
    {
        switch (e.Stat)
        {
            case TechStat.StatusDuration:
                double s = e.Amount / SimConstants.TicksPerSecond;
                return $"{Num(Math.Abs(s))} s {(s > 0 ? "longer" : "shorter")}";
            case TechStat.AbilityCooldown:
                double cd = Ability(faction, unitName).Cooldown;
                return $"from {Num(cd)} to {Num(cd + e.Amount / SimConstants.TicksPerSecond)} s";
            case TechStat.Range: return $"{Signed(e.Amount)} m";
            case TechStat.Hp: return $"{Signed(e.Amount)} HP";
            case TechStat.Attack: return $"{Signed(e.Amount)} attack";
            default: return $"{Signed(e.Amount)} armor";
        }
    }

    /// <summary>
    /// The one thing an effect changes, by its player-facing name: its unit, or (D30) for a <c>statusDuration</c> its status
    /// (the pages and descriptions name the status, "Blood-oil Frenzy duration +4 s").
    /// </summary>
    private static string UnitName(TechEffect e) => UnitName(Data, e);

    /// <summary><see cref="UnitName(TechEffect)"/> on <paramref name="data"/> (D44: the grant rows run on a mutated copy).</summary>
    private static string UnitName(GameData data, TechEffect e)
    {
        if (e.Stat == TechStat.StatusDuration)
        {
            Assert.Single(e.Statuses);
            return data.Statuses[e.Statuses[0]].DisplayName;
        }
        Assert.Single(e.Units);
        return data.Units[e.Units[0]].DisplayName;
    }

    /// <summary>The keys an effect targets: its units', or a <c>statusDuration</c>'s statuses'.</summary>
    private static string Targets(TechEffect e) => e.Stat == TechStat.StatusDuration
        ? string.Join(", ", e.Statuses.Select(x => Data.Statuses[x].Key))
        : string.Join(", ", e.Units.Select(x => Data.Units[x].Key));

    /// <summary>
    /// One field of a pin: fails naming the tech (<paramref name="where"/>), the field and both values, "page X vs data Y"
    /// (BUG-0132), so a one-sided edit says at a glance which side moved.
    /// </summary>
    private static void Pin<T>(string where, string field, T page, T data) =>
        Assert.True(EqualityComparer<T>.Default.Equals(page, data), $"{where} {field}: page {page} vs data {data}");

    /// <summary>Numbers in pinned text format invariantly (QA's culture rows run these pins under ar-SA, where -1 gets a mark).</summary>
    private static string Inv(FormattableString text) => FormattableString.Invariant(text);

    private static string Join(IEnumerable<string> ids) => string.Join(", ", ids.OrderBy(i => i, StringComparer.Ordinal));

    private static string Seconds(int ticks) => Num((double)ticks / SimConstants.TicksPerSecond) + " s";

    [Fact]
    public void A_EachFaction_ShipsExactlyItsFactionUpgrade_AsTheDocsSay()
    {
        // "page" here is the typed table above, copied from the pages.
        foreach (string faction in Factions)
        {
            var u = ContentFactions.Typed(Upgrade, faction, "TechContentTests.Upgrade");
            string where = $"{faction} {u.Id}";
            Pin(where, "techs file ids", u.Id, string.Join(", ", FileList(faction).Select(n => (string)n!["id"]!)));
            TechDef[] own = FactionTechs(faction);
            Pin(where, "faction tech count", 1, own.Length);
            TechDef t = own[0];
            Pin(where, "id", u.Id, t.Key);
            Pin(where, "name", u.Name, t.DisplayName);
            Pin(where, "researched at", BuildingSlot.Forge, t.ResearchedAtSlot);
            Pin(where, "cost", Inv($"{u.Gold} / {u.Wood}"), Inv($"{t.CostGold} / {t.CostWood}"));
            Pin(where, "time", Inv($"{u.Seconds} s"), Seconds(t.ResearchTicks));
            Pin(where, "requires", Join(u.Requires), Join(t.Requires));
            // D30: the effects whose rows land later are all in the data or none (RuleRowClaims says which the page allows).
            var effects = u.Effects;
            if (Landing.TryGetValue(faction, out var later) && t.Effects.Length == u.Effects.Length + later.Length) effects = u.Effects.Concat(later).ToArray();
            Pin(where, "effect count", effects.Length, t.Effects.Length);
            for (int i = 0; i < effects.Length; i++)
            {
                (string stat, double amount, string unit) = effects[i];
                TechEffect e = t.Effects[i];
                double sim = stat is "abilityCooldown" or "statusDuration" ? amount * SimConstants.TicksPerSecond : amount;
                Pin(where, $"effect {i}", $"{stat} {Num(sim)}", $"{DataLimits.TechStatIds[(int)e.Stat]} {Num(e.Amount)}");
                Pin(where, $"effect {i} {(stat == "statusDuration" ? "statuses" : "units")}", unit, Targets(e));
                Pin(where, $"effect {i} filters", "attackType -1, siege -1, tags 0", Inv($"attackType {e.AttackType}, siege {e.Siege}, tags {e.Tags.Length}"));
                if (stat != "statusDuration") Pin(where, $"effect {i} statuses", 0, e.Statuses.IsDefault ? 0 : e.Statuses.Length);
            }

            // The file holds seconds and the slot id, not ticks.
            JsonNode f = FileList(faction)[0]!;
            Pin(where, "file researchedAt", "forge", (string)f["researchedAt"]!);
            Pin(where, "file researchTime", (double)u.Seconds, (double)f["researchTime"]!);
            Pin(where, "file effect amounts", string.Join(", ", effects.Select(e => Num(e.Amount))),
                string.Join(", ", f["effects"]!.AsArray().Select(n => Num((double)n!["amount"]!))));
        }
    }

    /// <summary>The head of a page's faction upgrade line: "Age II, at the Armory, 200 G / 150 W, 45 s. ".</summary>
    internal static readonly Regex UpgradeHead = new(@"^(?<req>.+?), at the (?<at>.+?), (?<g>\d+) G / (?<w>\d+) W, (?<s>[\d.]+) s\. ");

    [Fact]
    public void B_ThePagesFactionUpgradeLine_MatchesTheData()
    {
        foreach (string faction in Factions)
        {
            TechDef t = Assert.Single(FactionTechs(faction));
            string where = $"{faction}.md faction upgrade {t.Key}";
            string line = FactionPage.Paragraph(faction, "Faction upgrade: " + t.DisplayName);
            Match m = UpgradeHead.Match(line);
            Assert.True(m.Success, $"{where} line: page '{line}' does not start '<requires>, at the <building>, <g> G / <w> W, <s> s. '");
            Pin(where, "requires", m.Groups["req"].Value, RequiresText.Cell(Data, t.Requires));
            Pin(where, "researched at", m.Groups["at"].Value, ForgeName(faction));
            Pin(where, "cost", $"{m.Groups["g"].Value} / {m.Groups["w"].Value}", Inv($"{t.CostGold} / {t.CostWood}"));
            Pin(where, "time", m.Groups["s"].Value + " s", Seconds(t.ResearchTicks));
            for (int i = 0; i < t.Effects.Length; i++)
            {
                TechEffect e = t.Effects[i];
                string unit = UnitName(e);
                string phrase = PagePhrase(faction, e, unit, out string ability);
                Assert.True(line.Contains(phrase, StringComparison.Ordinal), $"{where} effect {i}: page '{line}' vs data '{phrase}'");
                // The unit is named, or (for a cooldown) its ability, which the Abilities table ties to the unit.
                Assert.True(line.Contains(unit, StringComparison.Ordinal) || (ability.Length > 0 && line.Contains(ability, StringComparison.Ordinal)),
                    $"{where} effect {i} unit: page '{line}' vs data '{unit}'{(ability.Length > 0 ? $" or '{ability}'" : "")}");
            }
            // D44: an ability the tech unlocks (its requires names the tech) is a grant the line states, both ways.
            List<string> grants = GrantLineProblems(Data, t, line);
            Assert.True(grants.Count == 0, $"{where}:\n" + string.Join("\n", grants));
        }
    }

    /// <summary>
    /// D44 (docs/01 2026-11-29 (c) (4), shadow.md D43 Q1): what a tech grants beside its stat effects. Each ability whose
    /// <c>requires</c> names the tech, with the unit whose <c>abilities</c> list carries it (one pair per carrier), in ability
    /// order. A tech granting an ability carries no stat effect for it (Wraith-binding's <c>effects</c> is empty), so the pages'
    /// "&lt;unit&gt; gains &lt;ability&gt;" is read from here.
    /// </summary>
    internal static (UnitDef Unit, AbilityDef Ability)[] Grants(GameData data, TechDef t) =>
        data.Abilities.Where(a => a.Requires.Contains(t.Key))
            .SelectMany(a => data.Units.Where(u => u.Abilities.Contains(a.Id)).Select(u => (u, a)))
            .ToArray();

    /// <summary>The Techs table's and the upgrade line's words for one grant: "K'risnan Sorcerer gains Summon Wraiths".</summary>
    internal static string GrantPhrase(UnitDef unit, AbilityDef ability) => $"{unit.DisplayName} gains {ability.DisplayName}";

    /// <summary>
    /// The Techs table's Effects cell as the data gives it (D44): each stat effect's phrase, then each grant's
    /// (<see cref="GrantPhrase"/>), joined by "; ". Equality with the page's cell holds both ways.
    /// </summary>
    internal static string EffectsCell(GameData data, string faction, TechDef t)
    {
        IEnumerable<string> effects = t.Effects.Select(e => UnitName(data, e) + " " + PagePhrase(faction, e, UnitName(data, e), out _));
        return string.Join("; ", effects.Concat(Grants(data, t).Select(g => GrantPhrase(g.Unit, g.Ability))));
    }

    /// <summary>"gain Summon Wraiths" / "gains Summon Wraiths": a grant the line states, by any ability's name.</summary>
    private static Regex GainsAbility(AbilityDef a) => new($@"\bgains? {Regex.Escape(a.DisplayName)}\b", RegexOptions.CultureInvariant);

    /// <summary>
    /// D44: the faction upgrade line (<paramref name="line"/>, bold removed) against <paramref name="t"/>'s grants, both ways.
    /// Every grant is stated as "&lt;unit&gt; gains &lt;ability&gt;" (or the plural "&lt;unit&gt;s gain &lt;ability&gt;", as
    /// "K'risnan Sorcerers gain Summon Wraiths"); every "gain(s) &lt;ability&gt;" the line states, for any loaded ability, is a
    /// grant of this tech, after its carrier's name. An ability that names the tech but no unit carries is a problem too.
    /// </summary>
    internal static List<string> GrantLineProblems(GameData data, TechDef t, string line)
    {
        var problems = new List<string>();
        (UnitDef Unit, AbilityDef Ability)[] grants = Grants(data, t);
        foreach (AbilityDef a in data.Abilities.Where(a => a.Requires.Contains(t.Key) && !grants.Any(g => g.Ability.Id == a.Id)))
            problems.Add($"grant {a.Key}: its requires names {t.Key}, but no unit's abilities list carries it");
        foreach ((UnitDef u, AbilityDef a) in grants)
            if (!line.Contains(GrantPhrase(u, a), StringComparison.Ordinal) && !line.Contains($"{u.DisplayName}s gain {a.DisplayName}", StringComparison.Ordinal))
                problems.Add($"grant: page '{line}' does not say '{GrantPhrase(u, a)}' (data: {a.Key} requires {t.Key}, carried by {u.Key})");
        foreach (AbilityDef a in data.Abilities)
            foreach (Match m in GainsAbility(a).Matches(line))
            {
                (UnitDef Unit, AbilityDef Ability)[] mine = grants.Where(g => g.Ability.Id == a.Id).ToArray();
                if (mine.Length == 0)
                {
                    problems.Add($"grant: page says '{m.Value}', but {a.Key}'s requires {(a.Requires.IsDefaultOrEmpty ? "is none" : "is " + string.Join(", ", a.Requires))}, not {t.Key}");
                    continue;
                }
                string before = line[..m.Index];
                bool plural = m.Value.StartsWith("gain ", StringComparison.Ordinal);
                if (!mine.Any(g => before.EndsWith(g.Unit.DisplayName + (plural ? "s " : " "), StringComparison.Ordinal)))
                    problems.Add($"grant: page '{m.Value}' does not follow its carrier's name ({string.Join(" / ", mine.Select(g => g.Unit.DisplayName))}): '{line}'");
            }
        return problems;
    }

    // ---- D44: a tech's grants (an ability whose requires names it), read both ways ----

    private static string ShadowLine() => FactionPage.Paragraph("shadow", "Faction upgrade: Wraith-binding");

    private static TechDef WraithBinding(GameData data) => data.Techs[data.FindTech("shadow_wraith_binding")];

    /// <summary>The shipped Wraith-binding grants exactly Summon Wraiths to the K'risnan Sorcerer, and its cell and line say so.</summary>
    [Fact]
    public void Grants_WraithBinding_GrantsSummonWraithsToTheKrisnanSorcerer_AndThePageSaysSo()
    {
        TechDef t = WraithBinding(Data);
        Assert.Empty(t.Effects);
        Assert.Equal(new[] { ("shadow_krisnan_sorcerer", "summon_wraiths") }, Grants(Data, t).Select(g => (g.Unit.Key, g.Ability.Key)).ToArray());
        string cell = FactionPage.Table("shadow", "Techs").Single(r => r[0] == t.Key)[6];
        Assert.Equal(cell, EffectsCell(Data, "shadow", t));
        Assert.Empty(GrantLineProblems(Data, t, ShadowLine()));
        // The other factions' upgrades grant nothing: their cells are their stat effects alone.
        foreach (TechDef other in Data.Techs.Where(x => x.Faction >= 0 && x.Key != t.Key)) Assert.Empty(Grants(Data, other));
    }

    /// <summary>
    /// The upgrade line read both ways: a grant said of the wrong unit, a grant of the wrong ability, no grant sentence, and a
    /// grant the tech does not give are each named.
    /// </summary>
    [Theory]
    [InlineData("K'risnan Sorcerers gain Summon Wraiths", "Edur Warriors gain Summon Wraiths", "does not follow its carrier's name")]
    [InlineData("K'risnan Sorcerers gain Summon Wraiths", "K'risnan Sorcerers gain Shadow-step", "but shadow_step's requires is none")]
    [InlineData("K'risnan Sorcerers gain Summon Wraiths", "K'risnan Sorcerers gain Shadow-step", "does not say 'K'risnan Sorcerer gains Summon Wraiths'")]
    [InlineData("K'risnan Sorcerers gain Summon Wraiths", "K'risnan Sorcerers grow stronger", "does not say 'K'risnan Sorcerer gains Summon Wraiths'")]
    [InlineData("K'risnan Sorcerers gain Summon Wraiths", "K'risnan Sorcerers gain Summon Wraiths and Edur Warriors gain Sandstorm", "but sandstorm's requires is none")]
    public void Grants_AnEditedUpgradeLine_IsNamed(string find, string replace, string want)
    {
        TechDef t = WraithBinding(Data);
        string line = ShadowLine();
        Assert.Contains(find, line, StringComparison.Ordinal);
        List<string> problems = GrantLineProblems(Data, t, line.Replace(find, replace, StringComparison.Ordinal));
        Assert.True(problems.Any(p => p.Contains(want, StringComparison.Ordinal)), $"expected '{want}', got:\n" + string.Join("\n", problems));
    }

    /// <summary>The Techs table's Effects cell read both ways: the wrong unit, the wrong ability, no grant, or an extra grant differs from the data's cell.</summary>
    [Theory]
    [InlineData("Edur Warrior gains Summon Wraiths")]
    [InlineData("K'risnan Sorcerer gains Shadow-step")]
    [InlineData("—")]
    [InlineData("")]
    [InlineData("K'risnan Sorcerer gains Summon Wraiths; K'risnan Sorcerer gains Shadow-step")]
    public void Grants_AnEditedEffectsCell_DiffersFromTheData(string cell) =>
        Assert.NotEqual(cell, EffectsCell(Data, "shadow", WraithBinding(Data)));

    /// <summary>
    /// The data side: with Summon Wraiths' requires taken out the line's grant is a grant the tech does not give, and the cell
    /// the data gives is empty; with the K'risnan Sorcerer no longer listing it, no unit carries the grant.
    /// </summary>
    [Fact]
    public void Grants_ACopyWithoutTheRequiresOrTheCarrier_IsNamed()
    {
        GameData free = AiScenes.DataWith(dir => dir.EditJson("factions/shadow/abilities.json", root =>
            root["abilities"]!.AsArray().Single(a => (string)a!["id"]! == "summon_wraiths")!.AsObject().Remove("requires")));
        TechDef t = WraithBinding(free);
        Assert.Empty(Grants(free, t));
        Assert.Equal("", EffectsCell(free, "shadow", t));
        Assert.Contains(GrantLineProblems(free, t, ShadowLine()), p => p.Contains("but summon_wraiths's requires is none", StringComparison.Ordinal));

        GameData uncarried = AiScenes.DataWith(dir => dir.SetUnitField("shadow", "shadow_krisnan_sorcerer", "abilities", "[\"shadow_step\"]"));
        t = WraithBinding(uncarried);
        Assert.Contains(GrantLineProblems(uncarried, t, ShadowLine()), p => p.Contains("no unit's abilities list carries it", StringComparison.Ordinal));
    }

    [Fact]
    public void C_ThePagesTechsTable_MatchesTheData()
    {
        foreach (string faction in Factions)
        {
            TechDef[] techs = FactionTechs(faction);
            (string[] header, _) = PageTables.NamedTable(PageTables.FactionLines(faction), "Techs", faction + ".md");
            Assert.True(header.SequenceEqual(TechColumns),
                $"{faction}.md Techs header: page '{string.Join(" | ", header)}' vs '{string.Join(" | ", TechColumns)}'");
            string[][] rows = FactionPage.Table(faction, "Techs");
            Pin($"{faction}.md Techs", "row count", rows.Length, techs.Length);
            int f = Data.FindFaction(faction);
            foreach (string[] c in rows)
            {
                // Id | Name | Researched at | Cost (G/W) | Time (s) | Requires | Effects
                Assert.Equal(TechColumns.Length, c.Length);
                string where = $"{faction}.md Techs row {c[0]}";
                TechDef? t = techs.SingleOrDefault(x => x.Key == c[0]);
                Assert.True(t != null, $"{where} id: page {c[0]} vs data [{string.Join(", ", techs.Select(x => x.Key))}]");
                Pin(where, "name", c[1], t!.DisplayName);
                Pin(where, "researched at", c[2], Data.Buildings.Single(b => b.Faction == f && b.Slot == t.ResearchedAtSlot).DisplayName);
                (int g, int w) = FactionPage.Cost(c[3]);
                Pin(where, "cost", Inv($"{g} / {w}"), Inv($"{t.CostGold} / {t.CostWood}"));
                Pin(where, "time", c[4] + " s", Seconds(t.ResearchTicks));
                Pin(where, "requires", c[5], RequiresText.Cell(Data, t.Requires));
                Pin(where, "effects", c[6], EffectsCell(Data, faction, t));
            }
        }
    }

    [Fact]
    public void D_Descriptions_StateEveryEffectWithItsNumber_AndTheirRequirements()
    {
        foreach (string faction in Factions)
            foreach (TechDef t in FactionTechs(faction))
            {
                string d = t.Description;
                Assert.True(d.Length <= 160, $"{t.Key}: {d.Length} chars");
                Assert.Equal(d.Trim(), d);
                Assert.EndsWith(".", d);
                int sentences = d.Split(". ").Length;
                Assert.True(sentences <= 2, $"{t.Key}: {sentences} sentences");
                foreach (TechEffect e in t.Effects)
                {
                    string unit = UnitName(e);
                    string phrase = DescriptionPhrase(faction, e, unit);
                    Assert.True(d.Contains(unit, StringComparison.Ordinal), $"{t.Key} should name {unit}");
                    Assert.True(d.Contains(phrase, StringComparison.Ordinal), $"{t.Key} should say '{phrase}'");
                    if (e.Stat == TechStat.AbilityCooldown)
                        Assert.True(d.Contains(Ability(faction, unit).Ability, StringComparison.Ordinal), $"{t.Key} should name the ability");
                }
                RequiresText.AssertMatches(Data, t.Key, d, t.Requires);
            }
    }

    // ---- D4: the seven shared techs in common/techs.json, pinned to docs/02 "Tech" ----

    private static readonly string Doc02 = Path.Combine("docs", "02-game-design.md");

    /// <summary>The shared techs' names (docs/02 "Ages" and "Forge upgrades"; level II adds " II").</summary>
    private static readonly (string Id, string Name)[] Shared =
    {
        ("age_ii", "Age II"),
        ("melee_weapons_1", "Melee Weapons"), ("melee_weapons_2", "Melee Weapons II"),
        ("ranged_weapons_1", "Ranged Weapons"), ("ranged_weapons_2", "Ranged Weapons II"),
        ("armor_1", "Armor"), ("armor_2", "Armor II"),
    };

    /// <summary>
    /// docs/02 "Forge upgrades" rows, typed: the two levels' ids, and how docs/03 "Implementation (M3-5)" maps the
    /// Effect column's target to <c>appliesTo</c> (attack type key or null; siege 1 / 0 / -1 any).
    /// </summary>
    private static readonly (string Name, string Level1, string Level2, string Target, string? AttackType, int Siege)[] Forge =
    {
        ("Melee Weapons", "melee_weapons_1", "melee_weapons_2", "melee units", "melee", -1),
        ("Ranged Weapons", "ranged_weapons_1", "ranged_weapons_2", "pierce units and towers", "pierce", -1),
        ("Armor", "armor_1", "armor_2", "all non-siege units", null, 0),
    };

    /// <summary>The faction-neutral words a shared description uses for a building slot (it may not name a building).</summary>
    private static readonly Dictionary<BuildingSlot, string> SlotWord = new()
    {
        [BuildingSlot.InfantryHall] = "infantry",
        [BuildingSlot.RangedHall] = "ranged",
        [BuildingSlot.ShockHall] = "mounted",
        [BuildingSlot.Forge] = "upgrade",
        [BuildingSlot.CasterHall] = "caster",
        [BuildingSlot.SiegeWorks] = "siege",
        [BuildingSlot.WatchTower] = "tower",
    };

    private static readonly string[] CountWords = { "zero", "one", "two", "three", "four" };

    /// <summary>"+1 / +2 attack for melee units": the level I amount, the level II total, the stat and the target.</summary>
    private static readonly Regex ForgeEffect = new(@"^\+(?<a1>\d+) / \+(?<a2>\d+) (?<stat>\w+) for (?<target>.+)$");

    /// <summary>"100 G / 50 W, 30 s".</summary>
    private static readonly Regex ForgeCost = new(@"^(?<g>\d+) G / (?<w>\d+) W, (?<s>\d+) s$");

    private static TechDef Tech(string id)
    {
        int t = Data.FindTech(id);
        Assert.True(t >= 0, $"common/techs.json has no tech '{id}'");
        return Data.Techs[t];
    }

    /// <summary>"Infantry Hall" (as docs/02 writes a slot) or null when the text names no slot.</summary>
    private static BuildingSlot? PageSlot(string text) =>
        Enum.TryParse(text.Replace(" ", ""), out BuildingSlot s) && Enum.IsDefined(s) && !char.IsDigit(text[0]) ? s : null;

    /// <summary>The slot as docs/02 writes it: <c>InfantryHall</c> -> "Infantry Hall".</summary>
    private static string SlotName(BuildingSlot s) => Regex.Replace(s.ToString(), "(?<=[a-z])(?=[A-Z])", " ");

    private static void PinCost(string where, Match page, TechDef t)
    {
        Pin(where, "cost", $"{page.Groups["g"].Value} / {page.Groups["w"].Value}", Inv($"{t.CostGold} / {t.CostWood}"));
        Pin(where, "time", page.Groups["s"].Value + " s", Seconds(t.ResearchTicks));
    }

    [Fact]
    public void E_CommonTechs_AreExactlyAgeII_AndTheSixForgeUpgrades_UnderTheirDocNames()
    {
        TechDef[] common = Data.Techs.Where(t => t.Faction == -1).ToArray();
        Pin("common/techs.json", "ids", Join(Shared.Select(s => s.Id)), Join(common.Select(t => t.Key)));
        foreach ((string id, string name) in Shared)
            Pin(id, "name", name, Tech(id).DisplayName);
    }

    [Fact]
    public void F_TheForgeUpgradesTable_MatchesTheSharedTechs()
    {
        string[][] rows = FactionPage.DocTable(Doc02, "Forge upgrades", 3);
        // Upgrade | Effect | Level 1 | Level 2 (Age II): the header puts level 2 behind Age II.
        Assert.Contains("| Upgrade | Effect | Level 1 | Level 2 (Age II) |", FactionPage.DocText(Doc02, "Forge upgrades", 3));
        foreach (var u in Forge)
        {
            string[]? row = rows.SingleOrDefault(r => r[0] == u.Name);
            Assert.True(row != null, $"02 Forge upgrades row: page [{string.Join(", ", rows.Select(r => r[0]))}] vs data {u.Name}");
            Match fx = ForgeEffect.Match(row![1]);
            Assert.True(fx.Success, $"02 Forge upgrades {u.Name} effect: page '{row[1]}' is not '+a / +b <stat> for <units>'");
            Pin($"02 Forge upgrades {u.Name}", "target", u.Target, fx.Groups["target"].Value);
            int a1 = int.Parse(fx.Groups["a1"].Value, CultureInfo.InvariantCulture);
            int a2 = int.Parse(fx.Groups["a2"].Value, CultureInfo.InvariantCulture);
            string stat = fx.Groups["stat"].Value;

            for (int level = 1; level <= 2; level++)
            {
                TechDef t = Tech(level == 1 ? u.Level1 : u.Level2);
                string where = t.Key;
                Match cost = ForgeCost.Match(row[level + 1]);
                Assert.True(cost.Success, $"{where} cost: page '{row[level + 1]}' is not '<g> G / <w> W, <s> s'");
                PinCost(where, cost, t);
                Pin(where, "researched at", BuildingSlot.Forge, t.ResearchedAtSlot);
                Pin(where, "requires any-of", "none", t.RequiresAnyOfCount == 0 ? "none" : Inv($"{t.RequiresAnyOfCount} of {Join(t.RequiresAnyOf)}"));
                string[] pageRequires = level == 1 ? Array.Empty<string>() : new[] { u.Level1, "age_ii" };
                Pin(where, "requires", Join(pageRequires), Join(t.Requires));

                // Each level adds its share of the total (docs/03 M3-5: "+1 / +2" are totals).
                int amount = level == 1 ? a1 : a2 - a1;
                Pin(where, "effect count", 1, t.Effects.Length);
                TechEffect e = t.Effects[0];
                Pin(where, "effect", $"{stat} {Signed(amount)}", $"{DataLimits.TechStatIds[(int)e.Stat]} {Signed(e.Amount)}");
                string attackType = e.AttackType < 0 ? "any" : Data.DamageTable.DamageTypeKeys[e.AttackType];
                Pin(where, "applies to", Inv($"{u.Target}: attackType {u.AttackType ?? "any"}, siege {u.Siege}, no tags or units"),
                    Inv($"{u.Target}: attackType {attackType}, siege {e.Siege}, {(e.Tags.Length + e.Units.Length == 0 ? "no tags or units" : "tags or units set")}"));

                // The description says the amount and the target as the page does, the total on level II, and what it needs.
                string d = t.Description;
                string phrase = $"{Signed(amount)} {stat} for {u.Target}";
                Assert.True(d.Contains(phrase, StringComparison.Ordinal), $"{where} description effect: page '{phrase}' vs data '{d}'");
                if (level == 2)
                    Assert.True(d.Contains($"(+{a2} in all)", StringComparison.Ordinal), $"{where} description total: page '(+{a2} in all)' vs data '{d}'");
                string[] pageNeeds = pageRequires.Select(r => RequiresText.Name(Data, r)).ToArray();
                Pin(where, "description needs", string.Join(", ", pageNeeds.OrderBy(n => n, StringComparer.Ordinal)),
                    string.Join(", ", RequiresText.Needs(d).OrderBy(n => n, StringComparer.Ordinal)));
            }
        }

        // The table's faction upgrade row: Age II only, the same cost and time for every faction's upgrade.
        string[] fu = rows.Single(r => r[0] == "Faction upgrade");
        Pin("02 Forge upgrades Faction upgrade", "level 1", "—", fu[2]);
        Match fc = ForgeCost.Match(fu[3]);
        Assert.True(fc.Success, $"02 Forge upgrades Faction upgrade level 2: page '{fu[3]}'");
        foreach (string faction in Factions)
            foreach (TechDef t in FactionTechs(faction))
            {
                PinCost($"{faction} {t.Key}", fc, t);
                Pin($"{faction} {t.Key}", "requires", "age_ii", Join(t.Requires));
            }
    }

    /// <summary>"Age II researched at the Town Hall: 400 Gold / 200 Wood, 60 s."</summary>
    private static readonly Regex AgeLine = new(@"Age II researched at the (?<at>[A-Za-z ]+): (?<g>\d+) Gold / (?<w>\d+) Wood, (?<s>\d+) s\.");

    /// <summary>
    /// "Requires finished buildings in two different slots (any two of Infantry Hall, Ranged Hall, Shock Hall, Forge):"
    /// (D5: the data's any-of rule, met by distinct slots, docs/03 "Data format" <c>requiresAnyOf</c>).
    /// </summary>
    private static readonly Regex AgeAnyOf = new(@"Requires finished buildings in (?<k>\w+) different slots \(any (?<n>\w+) of (?<of>[^)]+)\):");

    /// <summary>
    /// The any-of rule again in plain words, right after the slot list: "...Forge): two production halls, or one hall and
    /// the Forge." (BUG-0200, folded in from QA's <c>AgesRuleQaTests</c>). The clause must end its bullet: only the next
    /// bullet ("- ...") or the end of the section may follow, so a sentence appended after it that contradicts it ("Or
    /// the Forge alone.") fails (BUG-0230 item 1). It is matched against the clause's own bullet read from the file's lines
    /// (<see cref="AgesClauseBullet"/>), not the space-joined section, so " - Or the Forge alone." written on the same line
    /// is not mistaken for the next bullet (BUG-0260).
    /// </summary>
    private static readonly Regex AgeClause = new(@"\(any \w+ of [^)]+\): (?<n>\w+) production halls, or (?<m>\w+) halls? and the Forge\.$");

    /// <summary>
    /// The docs/02 "### Ages" bullet that states the any-of rule: a bullet starts at a line beginning "- " and runs over
    /// its continuation lines (joined by spaces, trimmed, <c>**</c> removed) to the next such line, blank line or heading.
    /// Exactly one bullet may mention "production halls".
    /// </summary>
    internal static string AgesClauseBullet(string[] lines)
    {
        int i = PageTables.Heading(lines, "### Ages", "docs/02");
        var bullets = new List<string>();
        for (i++; i < lines.Length && !lines[i].StartsWith('#'); i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0) continue;
            if (lines[i].StartsWith("- ", StringComparison.Ordinal) || bullets.Count == 0) bullets.Add(line);
            else bullets[^1] += " " + line;
        }
        string[] withRule = bullets.Where(b => b.Contains("production halls", StringComparison.Ordinal)).ToArray();
        Assert.True(withRule.Length == 1, $"docs/02 Ages: {withRule.Length} bullets mention 'production halls', expected 1");
        return withRule[0].Replace("**", "");
    }

    /// <summary>
    /// The trailing clause (BUG-0200): with the three production halls and the Forge listed, "any n" means n halls, or
    /// n - 1 halls and the Forge, and the clause ends <paramref name="bullet"/>. A wrong rule sentence ("three production
    /// halls, or the Forge alone") or anything after it in the bullet fails.
    /// </summary>
    private static void CheckAgeClause(string bullet, TechDef t)
    {
        const string where = "age_ii";
        Match clause = AgeClause.Match(bullet);
        Assert.True(clause.Success, $"{where} Ages clause: bullet '{bullet}' does not end with '...): <n> production halls, or <n-1> hall(s) and the Forge.'");
        BuildingSlot[] clauseSlots = { BuildingSlot.InfantryHall, BuildingSlot.RangedHall, BuildingSlot.ShockHall, BuildingSlot.Forge };
        Pin(where, "Ages clause slots (three halls + Forge)", string.Join(", ", clauseSlots.OrderBy(s => s)),
            string.Join(", ", t.RequiresAnyOfSlots.Select(s => (BuildingSlot)s).OrderBy(s => s)));
        Pin(where, "Ages clause halls", clause.Groups["n"].Value, CountWords[t.RequiresAnyOfCount]);
        Pin(where, "Ages clause halls with the Forge", clause.Groups["m"].Value, CountWords[t.RequiresAnyOfCount - 1]);
    }

    private static string[] Doc02Lines() => PageTables.Lines(Doc02);

    /// <summary>The rule sentence as docs/02 writes it; the mutants below replace it in memory.</summary>
    private const string AgesRuleSentence = "two production halls, or one hall and the Forge.";

    /// <summary>
    /// G's clause check rejects every wrong or contradicted rule sentence QA found: the eight BUG-0230 mutants and BUG-0260's
    /// " - Or the Forge alone." on the same line, each written into docs/02's own lines in memory.
    /// </summary>
    [Theory]
    [InlineData("two production halls, or one hall and the Forge. Or the Forge alone.")]
    [InlineData("three production halls, or two halls and the Forge.")]
    [InlineData("two production halls, or the Forge alone.")]
    [InlineData("two production halls, or two halls and the Forge.")]
    [InlineData("two Barracks, or one Barracks and the Forge.")]
    [InlineData("one production hall, or one hall and the Forge.")]
    [InlineData("two production halls, or one hall and the Forge, or the Forge alone.")]
    [InlineData("three production halls, or the Forge alone.")]
    [InlineData("two production halls, or one hall and the Forge. - Or the Forge alone.")]
    public void G_AgesClause_RejectsAWrongOrContradictedRuleSentence(string mutant)
    {
        string[] lines = Doc02Lines();
        int at = Array.FindIndex(lines, l => l.EndsWith(AgesRuleSentence, StringComparison.Ordinal));
        Assert.True(at >= 0, $"docs/02: no line ends with '{AgesRuleSentence}'");
        lines[at] = lines[at][..^AgesRuleSentence.Length] + mutant;
        TechDef t = Tech("age_ii");
        // A mutant whose rule sentence no longer mentions "production halls" leaves no clause bullet: also a failure.
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => CheckAgeClause(AgesClauseBullet(lines), t));
    }

    /// <summary>"Age II unlocks: Caster Hall, Siege Works, ..., and the faction upgrade."</summary>
    private static readonly Regex AgeUnlocks = new(@"Age II unlocks: (?<u>[^.]+)\.");

    [Fact]
    public void G_TheAgesSection_MatchesAgeII_AndItsDescription()
    {
        string page = FactionPage.DocText(Doc02, "Ages", 3);
        TechDef t = Tech("age_ii");
        string d = t.Description;
        const string where = "age_ii";

        Match m = AgeLine.Match(page);
        Assert.True(m.Success, $"02 Ages: page '{page}' has no 'Age II researched at the <slot>: <g> Gold / <w> Wood, <s> s.'");
        Pin(where, "researched at", PageSlot(m.Groups["at"].Value), (BuildingSlot?)t.ResearchedAtSlot);
        PinCost(where, m, t);
        Pin(where, "requires", "", Join(t.Requires));

        // Any two of the listed slots: the data's any-of rule, and the description's "Needs two kinds of building: ...".
        Match any = AgeAnyOf.Match(page);
        Assert.True(any.Success, $"02 Ages: page '{page}' has no 'Requires finished buildings in <n> different slots (any <n> of <slots>):'");
        Pin(where, "requires distinct slots", any.Groups["k"].Value, CountWords[t.RequiresAnyOfCount]);
        BuildingSlot[] pageSlots = any.Groups["of"].Value.Split(", ")
            .Select(x => PageSlot(x.Trim()) ?? throw new InvalidOperationException($"02 Ages: '{x}' is no slot")).ToArray();
        Pin(where, "requires any-of count", any.Groups["n"].Value, CountWords[t.RequiresAnyOfCount]);
        Pin(where, "requires any-of slots", string.Join(", ", pageSlots.OrderBy(s => s)),
            string.Join(", ", t.RequiresAnyOfSlots.Select(s => (BuildingSlot)s).OrderBy(s => s)));
        var said = RequiresText.AnyOf(d);
        Assert.True(said != null, $"{where} description any-of: page 'Needs {any.Groups["n"].Value} kinds of building: ...' vs data '{d}'");
        Pin(where, "description any-of count", any.Groups["n"].Value, said!.Value.Count);
        Pin(where, "description any-of kinds", string.Join(", ", pageSlots.Select(s => SlotWord[s]).OrderBy(w => w, StringComparer.Ordinal)),
            string.Join(", ", said.Value.Kinds.OrderBy(w => w, StringComparer.Ordinal)));
        RequiresText.AssertMatches(Data, where, d, t.Requires);

        // The trailing clause (BUG-0200): with the three production halls and the Forge listed, "any n" means n halls, or
        // n - 1 halls and the Forge. A wrong rule sentence ("three production halls, or the Forge alone") fails here, and
        // so does anything after it in its bullet (read from the file's lines, BUG-0260).
        CheckAgeClause(AgesClauseBullet(Doc02Lines()), t);

        // What Age II unlocks, each item checked against the data and said in the description in neutral words.
        Match un = AgeUnlocks.Match(page);
        Assert.True(un.Success, $"02 Ages: page '{page}' has no 'Age II unlocks: ...'");
        var unlockSlots = new List<BuildingSlot>();
        foreach (string raw in un.Groups["u"].Value.Split(", "))
        {
            string item = raw.StartsWith("and ", StringComparison.Ordinal) ? raw[4..] : raw;
            if (PageSlot(item) is BuildingSlot slot)
            {
                unlockSlots.Add(slot);
                Assert.True(d.Contains(SlotWord[slot], StringComparison.Ordinal), $"{where} description unlock: page '{item}' ('{SlotWord[slot]}') vs data '{d}'");
            }
            else if (item == "the unique unit")
            {
                foreach (FactionDef f in Data.Factions)
                    foreach (UnitDef u in Data.Units.Where(x => x.Faction == f.Id && x.Slot == UnitSlot.Unique))
                        Pin($"{f.Key} {u.Key}", "requires", "age_ii", Join(u.Requires));
                Assert.True(d.Contains("unique unit", StringComparison.Ordinal), $"{where} description unlock: page '{item}' vs data '{d}'");
            }
            else if (item == "level II Forge upgrades")
            {
                // Which shared techs need Age II: exactly the three level IIs (F pins each).
                Pin(where, "shared techs needing it", Join(Forge.Select(x => x.Level2)),
                    Join(Data.Techs.Where(x => x.Faction == -1 && x.Requires.Contains("age_ii")).Select(x => x.Key)));
                Assert.True(d.Contains("level II", StringComparison.Ordinal), $"{where} description unlock: page '{item}' vs data '{d}'");
            }
            else if (item == "the faction upgrade")
            {
                foreach (TechDef ft in Data.Techs.Where(x => x.Faction >= 0))
                    Pin(ft.Key, "requires", "age_ii", Join(ft.Requires));
                Assert.True(d.Contains("faction upgrade", StringComparison.Ordinal), $"{where} description unlock: page '{item}' vs data '{d}'");
            }
            else Assert.Fail($"02 Ages: unlock '{item}' has no check here; add one");
        }
        foreach (FactionDef f in Data.Factions)
            Pin($"{f.Key} buildings", "needing Age II", string.Join(", ", unlockSlots.OrderBy(s => s)),
                string.Join(", ", Data.Buildings.Where(b => b.Faction == f.Id && b.Requires.Contains("age_ii")).Select(b => b.Slot).OrderBy(s => s)));
    }

    [Fact]
    public void H_SharedTechText_NamesNoFactionsThing_AndFitsTheCard()
    {
        // A shared tech is read by every faction: the player sees "Cadre Tower", so neither a building's name nor docs/02's
        // slot name ("Caster Hall") may appear, nor any unit, faction or faction tech name ("Moranth Supply"), in any
        // case (BUG-0155: "caster hall" and a faction tech's name used to pass, caught only by the 160-char limit).
        string[] forbidden = Data.Buildings.Select(b => b.DisplayName)
            .Concat(Enum.GetValues<BuildingSlot>().Select(SlotName))
            .Concat(Data.Units.Select(u => u.DisplayName))
            .Concat(Data.Factions.Select(f => f.DisplayName))
            .Concat(Data.Techs.Where(t => t.Faction >= 0).Select(t => t.DisplayName))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach ((string id, _) in Shared)
        {
            TechDef t = Tech(id);
            foreach (string text in new[] { t.DisplayName, t.Description })
                foreach (string name in forbidden)
                    Assert.False(text.Contains(name, StringComparison.OrdinalIgnoreCase), $"{id}: shared text names '{name}' (any case): '{text}'");
            string d = t.Description;
            Assert.True(d.Length <= 160, $"{id}: {d.Length} chars");
            Assert.True(d.Trim() == d && d.EndsWith('.'), $"{id}: '{d}' should be trimmed and end with '.'");
            int sentences = d.Split(". ").Length;
            Assert.True(sentences <= 2, $"{id}: {sentences} sentences");
        }
    }

    [Fact]
    public void I_NoShippedDescription_SaysARequirementOtherThanWithNeeds()
    {
        // BUG-0132: RequiresText.Needs reads only "needs", so a "requires Age II" or "after Age II" would escape every
        // requires check. Shipped text keeps to the one word.
        var texts = Data.Units.Select(u => (u.Key, u.Description))
            .Concat(Data.Buildings.Select(b => (b.Key, b.Description)))
            .Concat(Data.Techs.Select(t => (t.Key, t.Description)));
        foreach ((string key, string d) in texts)
        {
            Match m = RequiresText.OtherWords.Match(d);
            Assert.False(m.Success, $"{key}: description says '{m.Value}'; write requirements as 'needs ...': '{d}'");
        }
    }
}
