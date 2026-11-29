using Rts.Sim.Commands;
using Rts.Sim.Data;
using Xunit.Abstractions;

namespace Rts.Sim.Tests.QA;

/// <summary>
/// QA M5-4c-2 (2026-11-07-0926), criterion 6 "nothing but Hard moved": Normal v Normal and Easy v Normal whole matches on
/// Raraku seed 1, Pale Hills seeds 1 and 3 and Vathar Crossing seed 1, 36,000 ticks (or to the end). Each row folds the
/// state hash after every tick and every command either AI seat had accepted (kind, player, apply tick, sequence, type,
/// position bits, unit, target, flags) into one FNV-1a digest, pinned to what the same file printed on 6f6414b, the commit
/// before the Hard knobs (the file compiles on both). A digest that moves means Easy or Normal play differently.
/// M5-9a (2026-11-08): every row has a Normal seat, whose counter shift moves its digest (Raraku seed 1 Normal v Normal is
/// the one row the shift leaves unchanged); re-pinned with the old digest in each row's comment. With Normal's
/// <c>counterStrength</c> at 0 every row still gives its old digest (<c>CounterCompositionTests.TheNonHardPins_WithNormalStrengthZero_PlayAsBeforeThisTask</c>):
/// Easy itself plays as before. M5-9b (2026-11-09): the far expansion runs at every difficulty, so the four Pale Hills rows
/// move (both seats run out of gold there); the 8 pre-M5-9a digests are reproduced with Normal's strength, the starved wave
/// and the far expansion all at 0 (the same <c>CounterCompositionTests</c> row).
/// With <c>RTS_QA_DUMP</c> set to a folder the row writes its per-tick hashes and command lines there, to diff two trees.
/// </summary>
[Trait("Category", "Stress")]
public class NonHardMatchPinQaTests
{
    private readonly ITestOutputHelper _out;

    public NonHardMatchPinQaTests(ITestOutputHelper output) => _out = output;

    private const int Ticks = 36_000;

    [Theory]
    [InlineData("raraku", 1UL, AiDifficulty.Normal, "6D5572D79F59A74E 36000 2140")] // M6-S15 (the AI spends what it has, a hall-less seat's small drop-off, a hunt the defense cuts is resumed: BUG-1890 / 1893 / 1855): was 33D9D716C268A818 34444 1645; M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was 8F675407D4E6BD18 24354 1677; M6-S12 (the AI rules of 2026-11-16): was A56EBEF9B9602B80 36000 1879; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was CC29861809B2136C 36000 1746; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was A34087348965703F 28231 1503; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 5A6F64C1AF757499; M5-H6 (the house rule, the hunt's free starts, the leg fixes): was E0612240C3E713D2 28083 1476
    [InlineData("raraku", 1UL, AiDifficulty.Easy, "ADAE5D544E5A5434 23684 1365")] // M6-S15 (the AI spends what it has, a hall-less seat's small drop-off, a hunt the defense cuts is resumed: BUG-1890 / 1893 / 1855): was 212EC13B3160EBCC 23652 1362; M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was BB8F5963928F5F5D 25519 1527; M6-S12 (the AI rules of 2026-11-16): was F568B2C532D2335F 30320 1757; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was 8602141F12F3AD1E 31801 2518; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was C25F2BE046658B19 24498 1445; M7-3b (tech / ability ids by faction order; outcomes unchanged): was CFE55368B0CBD15D; M5-9a: was 0D877B9258F20265 24498 1448
    [InlineData("pale_hills", 1UL, AiDifficulty.Normal, "59F880F0B0558BA8 36000 4758")] // M6-SH4 A (BUG-1933, a seat that has attacked and lost its soldier buildings saves for one; the rule first holds at think 24,240, seat 0; the match now ends at 40,044): was BA76E12A86E87FD6 26594 2342; M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was 271F098B001325D6 33230 3221; M6-S12 (the AI rules of 2026-11-16): was 33B83760B0AED0B0 27498 1990; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was 95EEF7C2201FAA55 36000 2959; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was B2DABF941D3151B4 36000 3109; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 7A4B426913372A53; M5-9a: was 69C4358E67DF7FC3 34219 3144; round 1 D714943B782A74E0 36000 2599 (fix round 1, BUG-1154: seat 0 now starved too) 70635F3A0D539227 36000 2598; M5-9b: both seats expand to a free start (ends 48,858)
    [InlineData("pale_hills", 1UL, AiDifficulty.Easy, "13C7FC4266C24940 36000 3583")] // M6-SH4 A (BUG-1933, the forced reserve): was 9242E9E5E0EDF1FE 36000 3197; M6-S15 (the AI spends what it has, a hall-less seat's small drop-off, a hunt the defense cuts is resumed: BUG-1890 / 1893 / 1855): was 499535DA3C66F0F6 36000 3658; M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was FD53A098A430A51A 36000 2776; M6-S12 (the AI rules of 2026-11-16): was C3C5EFDCECCD03F7 36000 2742; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was AC2A02DF51003FCD 36000 2808; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was 2F22DC97C2B76A45 36000 2850; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 7BEB9DD74B7C779F; M5-9a: was 62F16C733AF6D9C8 36000 2601, then 9B5F2C36AE77DD3A 36000 2689; M5-9b: the far expansion (every difficulty)
    [InlineData("pale_hills", 3UL, AiDifficulty.Normal, "C1B79BD1BBEBD651 23807 1764")] // M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was 603ACD44251FAD40 36000 3224; D33 (the data track's balance pass: cadre_rush waves at 16 army pop, holy_war at 14): was A43873A41DF3238B 36000 2927; M6-S12 (the AI rules of 2026-11-16): was 9DF2B7E44885F32A 36000 3733; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was F01E17F038CB0FFE 27698 2409; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was B8F9C9DDC93F4156 33484 3354; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 9271EBE2FC074DC3; M5-H6: was 1D84903554D236D3 29514 2366; M5-9a: was C9CB142CF3C97C88 29562 3103, then 49143BF840792D0F 31891 2447; M5-9b: the far expansion
    [InlineData("pale_hills", 3UL, AiDifficulty.Easy, "FE0E797C55B1610D 36000 3334")] // M6-SH4 A (BUG-1933, the forced reserve): was 5B8623A53F74A2CD 36000 3317; M6-S15 (the AI spends what it has, a hall-less seat's small drop-off, a hunt the defense cuts is resumed: BUG-1890 / 1893 / 1855): was 405E5952D6D28032 36000 3586; M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was 09637B0E1F0FFF48 36000 3893; D33 (the data track's balance pass: cadre_rush waves at 16 army pop, holy_war at 14): was CDD103B130BCB760 36000 3465; M6-S12 (the AI rules of 2026-11-16): was 866C911C8EFA3C4B 32207 2945; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was 37D1BA6D5256E346 21671 1226; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was EA65627F2096D533 36000 2811; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 0819960BDEBD1EF9; M5-H6: was 08CE3315062BC646 36000 2811; M5-9a: was 4FF13AE84024D0BB 33524 3075; round 1 63DE1922B755D390 36000 2708, then 8FBFA3820C590F5A 36000 2606; M5-9b: the far expansion
    [InlineData("vathar_crossing", 1UL, AiDifficulty.Normal, "CA4FDC400A796EE0 22840 1441")] // M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was E7DC176341A9C107 23244 1288; M6-S12 (the AI rules of 2026-11-16): was D5D30C9F96B5ACF8 24266 1770; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was FD2DD3BA3E435493 24497 1588; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was 15606843729C070D 23322 1543; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 2D4804D993CBC56A; M5-H6: was 66A1290256133869 23043 1386; M5-9a: was 4FA98DA390936D9B 22794 1395
    [InlineData("vathar_crossing", 1UL, AiDifficulty.Easy, "430A883A95D40471 29739 2163")] // M6-S15 (the AI spends what it has, a hall-less seat's small drop-off, a hunt the defense cuts is resumed: BUG-1890 / 1893 / 1855): was 83EF643E7AE8B852 29664 2140; M6-S14 (the AI-play session: the hunt's resume, the worker floor, the rally search's memory, the blind re-scout's count, the rally point's memory): was 0554D0E7F8C6985A 27668 1226; M6-S12 (the AI rules of 2026-11-16): was 11612BEB249972B5 29594 2221; M6-SH2 (a site is no drop-off, an AI with no worker retrains: BUG-1520 / 1465): was 700007D59FB43873 26164 1595; M6-S10 (the Keep-corner cure, gatherOverlap 0.5): was B5A1F19E8F3537B6 27344 1790; M7-3b (tech / ability ids by faction order; outcomes unchanged): was 5DD4CB05A846BBF1; M5-9a: was 325B1E0137F84D8D 36000 1798
    public void AMatchWithoutHard_PlaysAsBeforeTheHardKnobs(string map, ulong seed, AiDifficulty first, string expected)
    {
        string got = Run(map, seed, first, null, out bool over);
        _out.WriteLine($"{map} seed {seed} {first} v Normal: {got}; match over {over}");
        Assert.Equal(expected, got);
    }

    /// <summary>
    /// One row's "digest ticks commands" on <paramref name="data"/> (the shipped data when null). M7-3: split out of the row
    /// so <c>Data/FactionOrderTests</c> plays the same rows on a copy with a third faction appended to the order.
    /// </summary>
    internal static string Run(string map, ulong seed, AiDifficulty first, GameData? data, out bool matchOver)
    {
        Simulation sim = MapFileTests.MapMatch(map, seed, false, out _, first, AiDifficulty.Normal, data);
        var log = new List<Command>();
        for (int p = 0; p < 2; p++) sim.AiOf(p)!.SentForTests = c => log.Add(c);
        string? dump = Environment.GetEnvironmentVariable("RTS_QA_DUMP");
        StreamWriter? w = dump == null ? null : new StreamWriter(Path.Combine(dump, $"{map}-{seed}-{first}.txt"));
        ulong digest = 14695981039346656037UL;
        int logged = 0;
        while (sim.TickNumber < Ticks && !sim.MatchOver)
        {
            sim.Tick();
            ulong h = sim.StateHash();
            digest = Fold(digest, h);
            w?.WriteLine($"T {sim.TickNumber} {h:X16}");
            for (; logged < log.Count; logged++)
            {
                Command c = log[logged];
                ulong[] words =
                {
                    (ulong)c.Kind, (ulong)(uint)c.Player, (ulong)(uint)c.Tick, (ulong)(uint)c.Sequence, (ulong)(uint)c.TypeId,
                    (ulong)(uint)BitConverter.SingleToInt32Bits(c.Position.X), (ulong)(uint)BitConverter.SingleToInt32Bits(c.Position.Y),
                    (ulong)(uint)c.Unit.Index, (ulong)(uint)c.Unit.Generation, (ulong)(uint)c.Target.Index, (ulong)(uint)c.Target.Generation,
                    c.TargetIsBuilding ? 1UL : 0UL, (ulong)(uint)c.Flags,
                };
                foreach (ulong word in words) digest = Fold(digest, word);
                w?.WriteLine($"C {c.Tick} p{c.Player} {c.Kind} u{c.Unit.Index}.{c.Unit.Generation} t{c.Target.Index}.{c.Target.Generation} b{c.TargetIsBuilding} ({c.Position.X:R},{c.Position.Y:R}) ty{c.TypeId} f{c.Flags}");
            }
        }
        w?.Dispose();
        matchOver = sim.MatchOver;
        return $"{digest:X16} {sim.TickNumber} {log.Count}";
    }

    private static ulong Fold(ulong digest, ulong word)
    {
        for (int b = 0; b < 8; b++)
        {
            digest ^= (word >> (8 * b)) & 0xFF;
            digest *= 1099511628211UL;
        }
        return digest;
    }
}
