using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Rts.Sim.Ai;
using Rts.Sim.Data;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.Content;

/// <summary>
/// D42 (BUG-1960, BUG-1961, BUG-1962), a measurement (rule 48: only preconditions asserted). The third search for the
/// Teblor <c>standard</c> plans, one per difficulty, on the computer player of <c>93e88b22</c>, against the whole bar of
/// docs/01 2026-11-24 ACCEPT (3)(c) (<see cref="DH10TeblorSwitchReportTests.Bar"/>). Each candidate starts from the list
/// its difficulty ships (<see cref="Base"/>: the shipped opening with that list as <c>buildOrder</c> and no
/// <c>buildOrders</c>, BUG-1771) and is named by its edits in <see cref="Apply"/>'s small language, so a row reads what it
/// changed. The row is D34's (<see cref="D34TeblorStepOrderReportTests.Play"/>: the Teblor against the Malazan on seat 0
/// and the Whirlwind on seat 1, the same difficulty on both seats, four maps, to 15:00); a candidate plays its own
/// difficulty only. The levers (rule 78, the brief's list) are each a step's time, pop mark, count, file position and
/// switch; the shared <c>attack</c> block and the Age II weights were not touched (each difficulty's list alone met its
/// whole bar). Outcome (2026-11-29, teblor.md "The unit mix, third search (D42)"): <see cref="Shipped"/> names the three
/// plans that ship (EH12, Nc, HST9H), each meeting every figure of its bar on the full row.
/// <c>D42_VARIANTS</c> (comma-separated names; default every variant of <c>D42_DIFFS</c>), <c>D42_DIFFS</c> (default all
/// three), <c>D42_SEEDS</c> (default 1, 2: reduced; 1-8 is the full 64), <c>D42_THREADS</c> (default 6, cap 12) narrow a
/// run; <c>D42_EXTRA</c> ("name|Difficulty|edits", entries split by "/") screens an unlisted candidate; <c>D42_SEATS</c>=1
/// prints one line a seat.
/// </summary>
[Trait("Category", "Stress")]
public class D42TeblorPlanSearchReportTests(ITestOutputHelper output)
{
    private static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    /// <summary>The difficulty a list key names ("easy" -> Easy).</summary>
    internal static string Key(AiDifficulty x) => x.ToString().ToLowerInvariant();

    /// <summary>
    /// The plan <paramref name="x"/> plays in the opening <paramref name="shipped"/> as a plain opening: its list
    /// (<c>buildOrders</c> entry, else <c>buildOrder</c>) as <c>buildOrder</c>, <c>buildOrders</c> removed (BUG-1771), every
    /// other field the opening's.
    /// </summary>
    internal static JsonObject AsPlain(JsonObject shipped, AiDifficulty x)
    {
        JsonObject o = JsonNode.Parse(shipped.ToJsonString())!.AsObject();
        JsonArray list = D38TeblorOrders.ListOf(o, Key(x));
        JsonNode copy = list.DeepClone();
        o.Remove("buildOrders");
        o["buildOrder"] = copy;
        return o;
    }

    /// <summary>The list <paramref name="x"/> plays on <c>93e88b22</c> (D38's, the D37 fixture of its difficulty), as a plain opening.</summary>
    internal static JsonObject Base(AiDifficulty x) => D37TeblorFixtureTests.Fixture(Key(x));

    /// <summary>
    /// A step's short key: the Age II steps by role, <c>gatherers</c> (the opening's) and <c>workers</c> (the eight at
    /// 10:00), <c>hut1</c>-<c>hut12</c> in file order, <c>age</c>, <c>lodge</c>, <c>woodcutters</c>, <c>javelin</c>.
    /// </summary>
    private static (string Do, string? Id, int Nth) StepOf(string key) => key switch
    {
        "gatherers" => ("train", "teblor_gatherer", 0),
        "workers" => ("train", "teblor_gatherer", 1),
        "lodge" => ("build", "teblor_war_lodge", 0),
        "woodcutters" => ("build", "teblor_woodcutters_lodge", 0),
        "javelin" => ("build", "teblor_javelin_ground", 0),
        "age" => ("research", "age_ii", 0),
        "breaker" => ("train", "teblor_breaker", 0),
        "carver" => ("build", "teblor_bloodwood_carver", 0),
        "anointing" => ("research", "teblor_blood_oil_anointing", 0),
        "rider" => ("train", "teblor_destrier_rider", 0),
        "dog" => ("train", "teblor_war_dog", 0),
        "hall" => ("build", "teblor_breakers_hall", 0),
        "expand" => ("expand", null, 0),
        "stables" => ("build", "teblor_stables", 0),
        "circle" => ("build", "teblor_shamans_circle", 0),
        "shaman" => ("train", "teblor_shaman", 0),
        "armor" => ("research", "armor_1", 0),
        _ when key.StartsWith("hut", StringComparison.Ordinal) => ("build", "teblor_hut", int.Parse(key[3..]) - 1),
        _ => throw new ArgumentException($"no step key '{key}'"),
    };

    private static int IndexOf(JsonArray order, string key)
    {
        var (what, id, nth) = StepOf(key);
        for (int i = 0; i < order.Count; i++)
            if ((string)order[i]!["do"]! == what && (string?)order[i]!["id"] == id && nth-- == 0) return i;
        throw new InvalidOperationException($"no step '{key}'");
    }

    /// <summary>
    /// <paramref name="o"/> with <paramref name="edits"/> applied (a copy). Edits are split by ";", each one of:
    /// <c>t:key=seconds</c> (a time trigger), <c>p:key=pop</c> (a pop trigger), <c>c:key=n</c> (count),
    /// <c>r+:key</c> / <c>r-:key</c> (<c>throughReserve</c> on / off), <c>n+:key</c> / <c>n-:key</c> (<c>noReserve</c> on /
    /// off), <c>b:key=target</c> / <c>a:key=target</c> (move the step just before / after the step <c>target</c>).
    /// </summary>
    internal static JsonObject Apply(JsonObject o, string edits)
    {
        JsonObject c = JsonNode.Parse(o.ToJsonString())!.AsObject();
        JsonArray order = c["buildOrder"]!.AsArray();
        foreach (string raw in edits.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int colon = raw.IndexOf(':');
            string op = raw[..colon], rest = raw[(colon + 1)..];
            string key = rest.Contains('=') ? rest[..rest.IndexOf('=')] : rest;
            string? arg = rest.Contains('=') ? rest[(rest.IndexOf('=') + 1)..] : null;
            JsonObject step = order[IndexOf(order, key)]!.AsObject();
            switch (op)
            {
                case "t": step["at"] = new JsonObject { ["time"] = int.Parse(arg!) }; break;
                case "p": step["at"] = new JsonObject { ["pop"] = int.Parse(arg!) }; break;
                case "c": step["count"] = int.Parse(arg!); break;
                case "r+": step["throughReserve"] = true; break;
                case "r-": step.Remove("throughReserve"); break;
                case "n+": step["noReserve"] = true; break;
                case "n-": step.Remove("noReserve"); break;
                case "b":
                case "a":
                    order.Remove(step);
                    int at = IndexOf(order, arg!);
                    order.Insert(op == "b" ? at : at + 1, step);
                    break;
                default: throw new ArgumentException($"no edit '{op}' in '{raw}'");
            }
        }
        return c;
    }

    /// <summary>
    /// Every candidate D42 measured: name, difficulty, edits to <see cref="Base"/> of that difficulty (empty: the shipped
    /// list). Screened on reduced rows (seeds 1-2); the ones in <see cref="FullRows"/> also on the full 64.
    /// </summary>
    internal static readonly (string Name, AiDifficulty Diff, string Edits)[] Candidates =
    {
        ("E0", AiDifficulty.Easy, ""),
        ("N0", AiDifficulty.Normal, ""),
        ("H0", AiDifficulty.Hard, ""),

        // --- Normal, screen 1 (seeds 1-4): the Breaker step's switch and time, the Breakers' Hall's place and time, the
        // expand step's place against the Age II train steps.
        ("NB", N, "r+:breaker"),
        ("NH", N, "b:hall=breaker"),
        ("NH8", N, "t:hall=510"),
        ("NX1", N, "a:expand=shaman"),
        ("NX2", N, "a:expand=workers"),
        ("NXS", N, "a:expand=stables"),
        ("NHB", N, "b:hall=breaker;r+:breaker"),
        ("NT9", N, "t:breaker=540"),
        ("NHX", N, "b:hall=breaker;a:expand=shaman"),
        // Screen 2: the Circle's time and place, the hall at 8:00, the expand at 9:00, the War-dog's switch, the Carver's
        // and the Stables' time.
        ("NC930", N, "t:circle=570"),
        ("NC10", N, "t:circle=600"),
        ("NCS930", N, "t:circle=570;t:shaman=570"),
        ("NH8X", N, "t:hall=480"),
        ("NX9", N, "t:expand=540"),
        ("NX9C10", N, "t:expand=540;t:circle=600"),
        ("NC10D", N, "t:circle=600;r+:dog"),
        ("NC10K", N, "t:circle=600;t:carver=570"),
        ("NCA", N, "a:circle=shaman"),
        ("NC10S", N, "t:circle=600;t:stables=570"),
        ("NH8C10", N, "t:hall=510;t:circle=600"),
        ("NC1030", N, "t:circle=630"),
        // Screen 3: the expand step later in time, and last in the file.
        ("NX930", N, "t:expand=570"),
        ("NX10", N, "t:expand=600"),
        ("NX1030", N, "t:expand=630"),
        ("NX11", N, "t:expand=660"),
        ("NX1130", N, "t:expand=690"),
        ("NX12", N, "t:expand=720"),
        ("NX10L", N, "t:expand=600;a:expand=workers"),
        ("NX11L", N, "t:expand=660;a:expand=workers"),
        ("NX9L", N, "t:expand=540;a:expand=workers"),
        ("NX10S", N, "t:expand=600;a:expand=shaman"),
        // Screen 4: the expand step between 8:00 and 9:00, with the hall and the Circle at 9:30.
        ("NX815", N, "t:expand=495"),
        ("NX830", N, "t:expand=510"),
        ("NX845", N, "t:expand=525"),
        ("NX830H", N, "t:expand=510;t:hall=570"),
        ("NX830C", N, "t:expand=510;t:circle=570;t:shaman=570"),
        ("NX830HC", N, "t:expand=510;t:hall=570;t:circle=570"),
        ("NX8HC", N, "t:hall=570;t:circle=570;t:shaman=570"),
        ("NX845HC", N, "t:expand=525;t:hall=570;t:circle=570"),
        // Screen 5, around NX845HC.
        ("NXA", N, "t:expand=525;t:hall=570;t:circle=570;r+:breaker"),
        ("NXB", N, "t:expand=525;t:hall=555;t:circle=570"),
        ("NXC", N, "t:expand=525;t:hall=570;t:circle=585"),
        ("NXD", N, "t:expand=530;t:hall=570;t:circle=570"),
        ("NXF", N, "t:expand=525;t:hall=570;t:circle=570;t:shaman=570"),
        ("NXG", N, "t:expand=520;t:hall=570;t:circle=570"),
        ("NXJ", N, "t:expand=525;t:hall=560;t:circle=570"),
        ("NXK", N, "t:expand=525;t:hall=585;t:circle=585"),
        ("NXL", N, "t:expand=525;t:hall=570;t:circle=600"),
        ("NXM", N, "t:expand=525;t:hall=565;t:circle=570"),
        // Full rows around NX845HC (Breaker 11, one seat short): one lever each.
        ("Na", N, "t:expand=525;t:hall=570;t:circle=570;t:stables=630"),
        ("Nb", N, "t:expand=525;t:hall=570;t:circle=570;r-:rider"),
        ("Nc", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630"),
        ("Nd", N, "t:expand=525;t:hall=570;t:circle=570;r+:breaker"),
        ("Ne", N, "t:expand=525;t:hall=570;t:circle=570;t:breaker=570"),
        ("Nf", N, "t:expand=525;t:hall=570;t:circle=570;t:anointing=630"),
        ("Ng", N, "t:expand=525;t:hall=570;t:circle=570;a:breaker=hall"),
        ("Nh", N, "t:expand=525;t:hall=570;t:circle=585"),
        ("Nac", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;t:stables=630"),
        ("Nch", N, "t:expand=525;t:hall=570;t:circle=585;t:carver=630"),
        ("Nc615", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=615"),
        // The levers not yet varied, around Nc (seeds 1-2).
        ("NL1", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;c:shaman=2"),
        ("NL2", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;b:carver=breaker"),
        ("NL3", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;b:shaman=carver"),
        ("NL4", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;n+:armor"),
        ("NL5", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;b:anointing=breaker"),
        ("NL6", N, "t:expand=525;t:hall=570;t:circle=570;t:carver=630;p:hut2=12"),

        // --- Easy, screen 1 (seeds 1-2): the switches, the Anointing's, Circle's, Stables', Carver's, hall's and Armor's
        // time, noReserve on armor_1, the Anointing's place, the Hut steps' pop marks.
        ("ES", E, "r-:shaman"),
        ("ER", E, "r-:rider"),
        ("ESR", E, "r-:shaman;r-:rider"),
        ("EA9", E, "t:anointing=540"),
        ("EC11", E, "t:circle=660"),
        ("EST11", E, "t:stables=660"),
        ("EK830", E, "t:carver=510"),
        ("EAR", E, "t:armor=840"),
        ("EAN", E, "n+:armor"),
        ("EH11", E, "t:hall=660"),
        ("EH2", E, "p:hut2=13"),
        ("EH3", E, "p:hut3=19;p:hut4=25;p:hut5=31"),
        ("EH3E", E, "p:hut3=14;p:hut4=19;p:hut5=24"),
        ("EAB", E, "b:anointing=breaker"),
        // Screen 2: the Hut marks.
        ("EH2A", E, "p:hut2=13;t:armor=840"),
        ("EH12", E, "p:hut2=12"),
        ("EH14", E, "p:hut2=14"),
        ("EH12A", E, "p:hut2=12;t:armor=840"),
        ("EH317", E, "p:hut3=17"),
        ("EH318", E, "p:hut3=18"),
        ("EH17", E, "p:hut1=7"),
        ("EH3A", E, "p:hut3=19;p:hut4=25;p:hut5=31;t:armor=840"),
        ("EH4", E, "p:hut4=24"),
        // The levers not yet varied, around EH12 (seeds 1-2).
        ("EL1", E, "p:hut2=12;c:shaman=2"),
        ("EL2", E, "p:hut2=12;b:carver=breaker"),
        ("EL3", E, "p:hut2=12;r-:dog"),
        ("EL4", E, "p:hut2=12;n+:armor"),
        ("EL5", E, "p:hut2=12;b:shaman=breaker"),
        ("EL6", E, "p:hut2=12;t:breaker=570"),
        ("EL7", E, "p:hut2=12;r+:breaker"),

        // --- Hard, screen 1 (seeds 1-4): the Shaman step's switch and place, the Breaker's switch, the expand's time, the
        // Stables' time and place, the Circle's time, the Hut marks, Armor's time.
        ("HS", H, "r+:shaman"),
        ("HSC", H, "b:shaman=carver"),
        ("HB", H, "r+:breaker"),
        ("HX9", H, "t:expand=540"),
        ("HXN", H, "t:expand=525;t:hall=570;t:circle=570"),
        ("HST9", H, "t:stables=540"),
        ("HSTH", H, "b:stables=hall"),
        ("HC830", H, "t:circle=510"),
        ("HH12", H, "p:hut2=12"),
        ("HSCS", H, "r+:shaman;b:shaman=carver"),
        ("HAR", H, "t:armor=840"),
        ("HX10", H, "t:expand=600"),
        // Screen 2, around HST9.
        ("HST9S", H, "t:stables=540;r+:shaman"),
        ("HST9H", H, "t:stables=540;p:hut2=12"),
        ("HST9SH", H, "t:stables=540;r+:shaman;p:hut2=12"),
        ("HST830", H, "t:stables=510"),
        ("HST9B", H, "t:stables=540;t:hall=510"),
        ("HSTb", H, "t:stables=540;b:stables=breaker"),
        ("HST9C", H, "t:stables=540;t:carver=630"),
        ("HST9BS", H, "t:stables=540;t:hall=510;r+:shaman"),
        ("HST8", H, "t:stables=480"),
        ("HST9X", H, "t:stables=540;t:expand=525"),
        ("HST9CH", H, "t:stables=540;t:carver=630;p:hut2=12"),
        // The levers not yet varied, around HST9H (seeds 1-2).
        ("HL1", H, "t:stables=540;p:hut2=12;c:shaman=2"),
        ("HL2", H, "t:stables=540;p:hut2=12;b:carver=breaker"),
        ("HL3", H, "t:stables=540;p:hut2=12;n+:armor"),
        ("HL4", H, "t:stables=540;p:hut2=12;b:anointing=breaker"),
        ("HL5", H, "t:stables=540;p:hut2=12;t:breaker=570"),
        ("HL6", H, "t:stables=540;p:hut2=12;t:anointing=570"),
        ("HL7", H, "t:stables=540;p:hut2=12;a:expand=shaman"),
    };

    private const AiDifficulty E = AiDifficulty.Easy, N = AiDifficulty.Normal, H = AiDifficulty.Hard;

    /// <summary>The candidates measured on the full 64 seats of their difficulty (the rest are reduced screens only).</summary>
    internal static readonly string[] FullRows =
    {
        "E0", "N0", "H0",
        "NX845HC", "NXJ", "NXM", "Na", "Nb", "Nc", "Nd", "Ne", "Nf", "Ng", "Nh", "Nac", "Nch", "Nc615",
        "EH12", "EH12A", "EH2A",
        "HST9", "HST9C", "HST9H", "HST9SH", "HST9CH",
    };

    /// <summary>The candidate each difficulty ships (teblor.md "The unit mix, third search (D42)"): each meets every figure of its bar on the full row.</summary>
    internal static string Shipped(AiDifficulty x) => x switch
    {
        AiDifficulty.Easy => "EH12",
        AiDifficulty.Normal => "Nc",
        _ => "HST9H",
    };

    /// <summary>Every candidate as (name, difficulty, edits, opening), <c>D42_EXTRA</c>'s after the listed ones.</summary>
    internal static List<(string Name, AiDifficulty Diff, string Edits, JsonObject Opening)> AllVariants(bool withExtra = false)
    {
        var list = new List<(string, AiDifficulty, string, JsonObject)>();
        foreach (var (n, x, e) in Candidates) list.Add((n, x, e, Apply(Base(x), e)));
        if (withExtra && Env("D42_EXTRA") is string extra)
            foreach (string entry in extra.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] f = entry.Split('|');
                AiDifficulty x = Enum.Parse<AiDifficulty>(f[1]);
                list.Add((f[0], x, f.Length > 2 ? f[2] : "", Apply(Base(x), f.Length > 2 ? f[2] : "")));
            }
        return list;
    }

    /// <summary>
    /// Every candidate loads as the Teblor <c>standard</c> on a shipped copy, keeps its base's steps (as a multiset of action
    /// and id) and every field but <c>buildOrder</c>, writes no switch <c>false</c> and no <c>noReserve</c> on the expand
    /// step (docs/01 2026-11-24 ACCEPT (1)(e)); names are unique; each base is the list its difficulty ships on <c>93e88b22</c>.
    /// </summary>
    [Fact]
    public void EveryCandidate_Loads_KeepsItsBasesSteps()
    {
        static string Steps(JsonObject o) => string.Join(", ", o["buildOrder"]!.AsArray().Select(s => $"{(string)s!["do"]!} {(string?)s["id"]}").OrderBy(k => k, StringComparer.Ordinal));
        var names = new HashSet<string>();
        foreach (var v in AllVariants())
        {
            Assert.True(names.Add(v.Name), $"{v.Name} twice");
            JsonObject b = Base(v.Diff);
            GameData d = TeblorOpeningVariantsReportTests.DataWith(v.Opening);
            Assert.Equal(b["buildOrder"]!.AsArray().Count, d.Ai[d.FindFaction("teblor")].Openings[0].BuildOrder.Length);
            Assert.Equal(Steps(b), Steps(v.Opening));
            foreach (var (field, value) in b)
                if (field != "buildOrder") Assert.True(JsonNode.DeepEquals(value, v.Opening[field]), $"{v.Name}: {field} differs from its base");
            Assert.Null(v.Opening["buildOrders"]);
            Assert.DoesNotContain(v.Opening["buildOrder"]!.AsArray(), s => (string)s!["do"]! == "expand" && s["noReserve"] != null);
            Assert.DoesNotContain(v.Opening["buildOrder"]!.AsArray(), s => s!["throughReserve"] is JsonValue f && !(bool)f);
            Assert.DoesNotContain(v.Opening["buildOrder"]!.AsArray(), s => s!["noReserve"] is JsonValue f && !(bool)f);
        }
        foreach (string n in FullRows) Assert.Contains(n, names);
        foreach (AiDifficulty x in Enum.GetValues<AiDifficulty>())
        {
            Assert.True(JsonNode.DeepEquals(Base(x)["buildOrder"], D37TeblorFixtureTests.Fixture(Key(x))["buildOrder"]), $"{x}'s base is not its D37 fixture");
            Assert.Contains(Shipped(x), FullRows);
            Assert.Equal(x, Candidates.Single(c => c.Name == Shipped(x)).Diff);
        }
    }

    /// <summary>The edit language does what it says on a known step (a regression for the harness itself).</summary>
    [Fact]
    public void TheEdits_DoWhatTheySay()
    {
        JsonObject b = Base(AiDifficulty.Normal);
        JsonObject c = Apply(b, "t:breaker=570;r+:breaker;c:shaman=2;b:expand=breaker;p:hut3=20;n+:armor;r-:rider");
        JsonArray o = c["buildOrder"]!.AsArray();
        int ex = IndexOf(o, "expand"), br = IndexOf(o, "breaker");
        Assert.Equal(ex + 1, br);
        Assert.Equal(570, (int)o[br]!["at"]!["time"]!);
        Assert.True((bool)o[br]!["throughReserve"]!);
        Assert.Equal(2, (int)o[IndexOf(o, "shaman")]!["count"]!);
        Assert.Equal(20, (int)o[IndexOf(o, "hut3")]!["at"]!["pop"]!);
        Assert.True((bool)o[IndexOf(o, "armor")]!["noReserve"]!);
        Assert.Null(o[IndexOf(o, "rider")]!["throughReserve"]);
        JsonObject d = Apply(b, "a:shaman=carver");
        JsonArray od = d["buildOrder"]!.AsArray();
        Assert.Equal(IndexOf(od, "carver") + 1, IndexOf(od, "shaman"));
        Assert.True(JsonNode.DeepEquals(b, Apply(b, "")));
    }

    /// <summary>One match as <see cref="D34TeblorStepOrderReportTests.Play"/> plays it, with a few more marks for the report's seat lines.</summary>
    internal sealed record Seat(string Variant, AiDifficulty Diff, ulong Seed, string Map, string Opponent, int DefeatedAt, int HallAt,
        int AnointedAt, bool[] Fielded, int BreakersHallAt, int StablesAt, int CircleAt, int CarverAt, int FirstBreakerAt, int Workers15, int Army15, int FirstWaveAt, int Army10);

    private const int Fifteen = 18_000;

    internal static Seat Play(string variant, GameData data, string map, string opponent, ulong seed, AiDifficulty diff)
    {
        int teblor = data.FindFaction("teblor");
        PlayerSeat t = new(teblor, SeatController.Ai, diff);
        PlayerSeat o = new(data.FindFaction(opponent), SeatController.Ai, diff);
        bool first = opponent != "whirlwind";
        PlayerSeat[] seats = first ? new[] { t, o } : new[] { o, t };
        int p = first ? 0 : 1;
        Simulation sim = map == "generated"
            ? AiScenes.Generated(seats, seed, false, out _, data: data)
            : AiScenes.Generated(seats, seed, false, out _, data: data,
                configure: c => c with { MapId = map, Map = c.Map with { Width = data.Maps[data.FindMap(map)].Size, Height = data.Maps[data.FindMap(map)].Size } });
        World w = sim.World;
        Assert.Equal(teblor, w.FactionOf(p));
        Assert.Equal("standard", sim.AiOf(p)!.Opening.Id);
        int hall = data.FindBuilding("teblor_longhouse"), carver = data.FindBuilding("teblor_bloodwood_carver"), circle = data.FindBuilding("teblor_shamans_circle"),
            bhall = data.FindBuilding("teblor_breakers_hall"), stables = data.FindBuilding("teblor_stables");
        int[] ageTwo = D33BalanceReportTests.AgeTwoUnits.Select(data.FindUnit).ToArray();
        var fielded = new bool[ageTwo.Length];
        int fell = -1, hallAt = -1, carverAt = -1, circleAt = -1, bhallAt = -1, stablesAt = -1, breakerAt = -1, waveAt = -1, army10 = 0;
        AiPlayer ai = sim.AiOf(p)!;
        while (sim.TickNumber < Fifteen)
        {
            sim.Tick();
            int now = sim.TickNumber;
            if (fell < 0 && w.IsDefeated(p)) fell = now;
            if (waveAt < 0 && ai.Board.WavesStarted > 0) waveAt = now;
            if (now == 12_000) army10 = ArmyWorth(w, data, p);
            if (now % SimConstants.TicksPerSecond != 0) continue;
            var u = w.Units;
            for (int s = 0; s < u.Capacity; s++)
            {
                if (!u.Alive[s] || u.Owner[s] != p) continue;
                int k = Array.IndexOf(ageTwo, u.TypeId[s]);
                if (k >= 0) fielded[k] = true;
                if (k == 2 && breakerAt < 0) breakerAt = now;
            }
            var bs = w.Buildings;
            int halls = 0;
            for (int s = 0; s < bs.Capacity; s++)
            {
                if (!bs.Alive[s] || bs.Owner[s] != p || bs.UnderConstruction[s]) continue;
                int ty = bs.TypeId[s];
                if (ty == hall) halls++;
                if (ty == carver && carverAt < 0) carverAt = now;
                if (ty == circle && circleAt < 0) circleAt = now;
                if (ty == bhall && bhallAt < 0) bhallAt = now;
                if (ty == stables && stablesAt < 0) stablesAt = now;
            }
            if (hallAt < 0 && halls >= 2) hallAt = now;
        }
        int workers = 0;
        for (int s = 0; s < w.Units.Capacity; s++)
            if (w.Units.Alive[s] && w.Units.Owner[s] == p && data.Units[w.Units.TypeId[s]].Slot == UnitSlot.Worker) workers++;
        int army = ArmyWorth(w, data, p);
        return new Seat(variant, diff, seed, map, opponent, fell, hallAt, w.TechResearchedTick(p, data.FindTech("teblor_blood_oil_anointing")),
            fielded, bhallAt, stablesAt, circleAt, carverAt, breakerAt, workers, army, waveAt, army10);
    }

    /// <summary>The gold + wood worth of <paramref name="p"/>'s live non-worker units.</summary>
    private static int ArmyWorth(World w, GameData data, int p)
    {
        int army = 0;
        for (int s = 0; s < w.Units.Capacity; s++)
        {
            if (!w.Units.Alive[s] || w.Units.Owner[s] != p) continue;
            UnitDef def = data.Units[w.Units.TypeId[s]];
            if (def.Slot != UnitSlot.Worker) army += def.UnitWorth;
        }
        return army;
    }

    /// <summary>The seven figures of <paramref name="g"/> (defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing).</summary>
    internal static int[] Figures(IReadOnlyCollection<Seat> g) => new[]
    {
        g.Count(r => r.DefeatedAt >= 0), g.Count(r => r.HallAt >= 0), g.Count(r => r.Fielded[1]), g.Count(r => r.Fielded[2]),
        g.Count(r => r.Fielded[3]), g.Count(r => r.Fielded[4]), g.Count(r => r.AnointedAt >= 0),
    };

    /// <summary>
    /// The seven figures as the page writes them, "!" on a miss of <paramref name="x"/>'s bar (scaled to the row's seats on a
    /// reduced row, only to rank), with the figures missed and the seats short.
    /// </summary>
    internal static (string Row, int Misses, int Short) Judge(int[] f, AiDifficulty x, int seats)
    {
        var bar = DH10TeblorSwitchReportTests.Bar(x);
        int[] least = { bar.MaxDefeated, bar.Hall, bar.Shaman, bar.Breaker, bar.Rider, bar.Dog, bar.Anointing };
        double scale = seats / 64.0;
        int misses = 0, shortBy = 0;
        var cells = new string[7];
        for (int i = 0; i < 7; i++)
        {
            if (least[i] < 0) { cells[i] = $"{f[i]}"; continue; }
            double limit = least[i] * scale;
            bool miss = i == 0 ? f[i] > limit : f[i] < limit;
            if (miss)
            {
                misses++;
                shortBy += (int)Math.Ceiling(i == 0 ? f[i] - limit : limit - f[i]);
            }
            cells[i] = $"{f[i]}{(miss ? "!" : "")}";
        }
        return (string.Join(" / ", cells), misses, shortBy);
    }

    /// <summary>
    /// One seat traced every 5 s from 7:00 (or a fifth field's second) to 15:00 (<c>D42_TRACE</c> = "candidate|seed|map|opponent[|from]"; nothing without it):
    /// the bank, the army, the think's reserved step, whether it may reserve and defends, and each Age II step's state
    /// (due / sent / done). Read only to choose the next candidates; not evidence.
    /// </summary>
    [Fact]
    public void OneSeat_Trace_Report()
    {
        if (Env("D42_TRACE") is not string spec) return;
        string[] f = spec.Split('|');
        var v = AllVariants(withExtra: true).Single(c => c.Name == f[0]);
        GameData data = TeblorOpeningVariantsReportTests.DataWith(v.Opening);
        int teblor = data.FindFaction("teblor");
        string map = f[2], opponent = f[3];
        int from = f.Length > 4 ? int.Parse(f[4]) : 420;
        PlayerSeat t = new(teblor, SeatController.Ai, v.Diff);
        PlayerSeat o = new(data.FindFaction(opponent), SeatController.Ai, v.Diff);
        bool first = opponent != "whirlwind";
        PlayerSeat[] seats = first ? new[] { t, o } : new[] { o, t };
        int p = first ? 0 : 1;
        Simulation sim = map == "generated"
            ? AiScenes.Generated(seats, ulong.Parse(f[1]), false, out _, data: data)
            : AiScenes.Generated(seats, ulong.Parse(f[1]), false, out _, data: data,
                configure: c => c with { MapId = map, Map = c.Map with { Width = data.Maps[data.FindMap(map)].Size, Height = data.Maps[data.FindMap(map)].Size } });
        AiPlayer ai = sim.AiOf(p)!;
        World w = sim.World;
        var steps = ai.Steps;
        string Name(int i) => i < 0 ? "-" : $"{i + 1}:{steps[i].Action.ToString().ToLowerInvariant()} {(steps[i].Target >= 0 && steps[i].Action == AiStepAction.Build ? data.Buildings[steps[i].Target].Id : steps[i].Action == AiStepAction.Train ? data.Units[steps[i].Target].Id : steps[i].Action == AiStepAction.Research ? data.Techs[steps[i].Target].Id : "")}".Replace("teblor_", "");
        output.WriteLine($"{v.Name} {v.Diff} seed {f[1]} {map} v {opponent} (player {p}); steps from 17: " + string.Join(", ", Enumerable.Range(17, steps.Length - 17).Select(Name)));
        while (sim.TickNumber < Fifteen)
        {
            sim.Tick();
            if (sim.TickNumber < from * 20 || sim.TickNumber % (5 * 20) != 0) continue;
            int army = 0, workers = 0;
            for (int s = 0; s < w.Units.Capacity; s++)
            {
                if (!w.Units.Alive[s] || w.Units.Owner[s] != p) continue;
                if (data.Units[w.Units.TypeId[s]].Slot == UnitSlot.Worker) workers++;
                else army += data.Units[w.Units.TypeId[s]].HalfPop;
            }
            var state = new System.Text.StringBuilder();
            for (int i = 0; i < steps.Length; i++)
            {
                if (i == 17) state.Append(' ');
                state.Append(ai.Board.StepDone[i] ? 'D' : ai.Board.StepDueTick[i] < 0 ? '.' : ai.Board.StepPending[i].Kind != PendingKind.None ? 'p' : 'w');
            }
            output.WriteLine($"{sim.TickNumber / 20 / 60}:{sim.TickNumber / 20 % 60:00} gold {w.Gold[p]} wood {w.Wood[p]} army {army / 2.0} workers {workers} pop {w.HalfPop[p] / 2.0}/{w.HalfPopCap[p] / 2.0} "
                + $"age {w.Age(p)} waves {ai.Board.WavesStarted} mayReserve {ai.MayReserve()} defending {ai.Board.Defending} steps {state}{(w.IsDefeated(p) ? " DEFEATED" : "")}");
        }
    }

    /// <summary>Each candidate on its own difficulty's row: the seven figures, "!" on a miss, the figures missed, the seats short.</summary>
    [Fact]
    public void Candidates_Row_Report()
    {
        string? only = Env("D42_VARIANTS");
        AiDifficulty[] diffs = (Env("D42_DIFFS") ?? "Easy,Normal,Hard").Split(',').Select(Enum.Parse<AiDifficulty>).ToArray();
        ulong[] seeds = (Env("D42_SEEDS") ?? "1,2").Split(',').Select(ulong.Parse).ToArray();
        var variants = AllVariants(withExtra: true).Where(v => diffs.Contains(v.Diff) && (only == null || only.Split(',').Contains(v.Name))).ToList();
        int threads = Math.Clamp(int.TryParse(Env("D42_THREADS"), out int n) ? n : 6, 1, 12);
        string[] maps = { "generated", "raraku", "pale_hills", "vathar_crossing" };
        string[] opponents = { "malazan", "whirlwind" };
        var jobs = new List<(string V, GameData D, string M, string O, ulong S, AiDifficulty X)>();
        foreach (var v in variants)
        {
            GameData d = TeblorOpeningVariantsReportTests.DataWith(v.Opening);
            output.WriteLine($"- {v.Name} ({v.Diff}, {d.ContentHash():X16}): {(v.Edits.Length == 0 ? "the shipped list" : v.Edits)}");
            foreach (ulong seed in seeds)
                foreach (string mp in maps)
                    foreach (string o in opponents) jobs.Add((v.Name, d, mp, o, seed, v.Diff));
        }
        var rows = new Seat[jobs.Count];
        var errors = new ConcurrentQueue<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
        {
            var j = jobs[i];
            try { rows[i] = Play(j.V, j.D, j.M, j.O, j.S, j.X); }
            catch (Exception e) { errors.Enqueue($"{j.V} {j.X} {j.S} {j.M} {j.O}: {e}"); }
        });
        Assert.True(errors.IsEmpty, string.Join("\n", errors));
        bool full = seeds.Length == 8 && seeds.Distinct().Count() == 8 && seeds.All(s => s is >= 1 and <= 8);
        output.WriteLine($"D42: {jobs.Count} matches to 15:00 in {clock.Elapsed.TotalSeconds:0} s on {threads} threads, seeds {string.Join(",", seeds)} "
            + $"({seeds.Length * 8} seats a row; {(full ? "full rows" : "REDUCED rows: not judged against the bar")})");
        output.WriteLine("| candidate | difficulty | defeated / 2nd Longhouse / Shaman / Breaker / Rider / War-dog / Anointing | misses | short | workers / army worth at 15:00 (sums) | army worth at 10:00 (sum) | first wave (mean of the seats that wave; seats) |");
        foreach (var v in variants)
        {
            var g = rows.Where(r => r.Variant == v.Name).ToList();
            var (row, misses, shortBy) = Judge(Figures(g), v.Diff, g.Count);
            var waved = g.Where(r => r.FirstWaveAt >= 0).ToList();
            string wave = waved.Count == 0 ? "none" : $"{(int)waved.Average(r => r.FirstWaveAt) / 20 / 60}:{(int)waved.Average(r => r.FirstWaveAt) / 20 % 60:00} ({waved.Count})";
            output.WriteLine($"| {v.Name} | {v.Diff} | {row} | {misses} | {shortBy} | {g.Sum(r => r.Workers15)} / {g.Sum(r => r.Army15)} | {g.Sum(r => r.Army10)} | {wave} | (of {g.Count})");
        }
        output.WriteLine("Per map (defeated / Shaman / Breaker / Rider / War-dog / Anointing):");
        foreach (var v in variants)
            output.WriteLine($"| {v.Name} | " + string.Join(" | ", maps.Select(mp =>
            {
                var g = rows.Where(r => r.Variant == v.Name && r.Map == mp).ToList();
                return $"{mp} {g.Count(r => r.DefeatedAt >= 0)}/{g.Count(r => r.Fielded[1])}/{g.Count(r => r.Fielded[2])}/{g.Count(r => r.Fielded[3])}/{g.Count(r => r.Fielded[4])}/{g.Count(r => r.AnointedAt >= 0)}";
            })) + " |");
        if (Env("D42_SEATS") != "1") return;
        output.WriteLine("Seats (candidate seed map opponent: defeatedAt hallAt anointedAt breakersHall stables circle carver firstBreaker fielded[jav,sha,bre,rid,dog] workers army):");
        foreach (var r in rows.OrderBy(r => r.Variant, StringComparer.Ordinal).ThenBy(r => r.Seed).ThenBy(r => r.Map, StringComparer.Ordinal).ThenBy(r => r.Opponent, StringComparer.Ordinal))
            output.WriteLine($"{r.Variant} {r.Seed} {r.Map} {r.Opponent}: {r.DefeatedAt} {r.HallAt} {r.AnointedAt} {r.BreakersHallAt} {r.StablesAt} {r.CircleAt} {r.CarverAt} {r.FirstBreakerAt} "
                + $"{string.Join("", r.Fielded.Select(f => f ? '1' : '0'))} {r.Workers15} {r.Army15}");
    }
}
