using System;
using System.Numerics;
using Rts.Sim.Commands;
using Rts.Sim.Data;
using Rts.Sim.Determinism;
using Rts.Sim.Entities;
using Rts.Sim.Map;

namespace Rts.Sim.Ai;

/// <summary>
/// One AI seat (M5-2, docs/03 "Implementation (M5-2)"): every <see cref="ThinkTicks"/> ticks it reads its own
/// <see cref="PlayerView"/> and sends commands through an <see cref="ICommandSink"/> (the sim's command door), never touching
/// the world. A think runs the base defense (<see cref="DefenseManager"/>, M5-4b), its opening's build order (M5-8a: the
/// <c>ai.json</c> opening picked at construction; <see cref="BuildOrderExecutor"/>), the scout (<see cref="ScoutManager"/>, M5-3), the economy (<see cref="EconomyManager"/>:
/// idle workers to gold and wood, houses before the cap), production (<see cref="ProductionManager"/>: the composition, when the build order sent nothing), then the army
/// (<see cref="MilitaryManager"/>, M5-3: rally, attack waves, retreat), then the abilities (<see cref="AbilityManager"/>, M5-4c).
/// </summary>
/// <remarks>
/// Built by the sim for each AI seat with a kept view and its own <see cref="SimRng"/> (seed and player). Its state (the
/// <see cref="Blackboard"/>, the census, the RNG, the opening pick) is not sim state: not hashed, and a replay plays back without it (the AI's
/// commands are in the log); a save stores it whole (M6-S3, <c>AiPlayer.Save.cs</c>). Allocates nothing after construction:
/// every buffer is sized from the match here.
/// </remarks>
internal sealed partial class AiPlayer
{
    private readonly ICommandSink _sink;
    private SimRng _rng;
    private bool _queueFull;

    /// <summary>Builds the AI of <paramref name="view"/>'s player with <paramref name="def"/> (its faction's <c>ai.json</c>) at <paramref name="difficulty"/>.</summary>
    internal AiPlayer(PlayerView view, GameData data, AiDef def, AiDifficulty difficulty, SimRng rng, ICommandSink sink)
    {
        View = view ?? throw new ArgumentNullException(nameof(view));
        Data = data ?? throw new ArgumentNullException(nameof(data));
        Def = def ?? throw new ArgumentNullException(nameof(def));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _rng = rng;
        Player = view.Player;
        Faction = view.Faction;
        Knobs = def.Difficulty(difficulty);
        Rules = data.AiRules;
        ThinkTicks = Math.Max(1, Knobs.ThinkTicks);
        OpeningIndex = PickOpening(def.Openings.Length, difficulty, ref _rng);
        Opening = def.Openings[OpeningIndex];
        Steps = def.Openings[OpeningIndex].BuildOrderFor(difficulty); // M7-9: resolved once; every step reader uses it
        int cols = ScoutManager.GridLines(view.MapWidth, Rules.ScoutGrid), rows = ScoutManager.GridLines(view.MapHeight, Rules.ScoutGrid);
        Board = new Blackboard(Steps.Length, view.UnitSlots, view.BuildingSlots, view.ResourceSlots, cols * rows,
            MilitaryManager.HuntPoints(cols, rows));
        Live = new int[data.Units.Length];
        Queued = new int[data.Units.Length];
        _limitSent = new int[data.Units.Length];
        _limitSentAt = new int[data.Units.Length];
        Array.Fill(_limitSentAt, -1);
        WorkerSlots = new int[view.UnitSlots];
        ArmySlots = new int[view.UnitSlots];
        OwnBuildingSlots = new int[view.BuildingSlots];
        OwnBuildingTypes = new int[view.BuildingSlots];
        OwnBuildingCells = new int[view.BuildingSlots];
        OwnBuildingSites = new bool[view.BuildingSlots];
        TownHallType = OfSlot(BuildingSlot.TownHall);
        HouseType = OfSlot(BuildingSlot.House);
        CampType = OfSlot(BuildingSlot.Camp);
        DepotType = FarExpansion.GoldFreeDropOff(data, Faction);
        IsWorkerType = new bool[data.Units.Length];
        for (int t = 0; t < data.Units.Length; t++) IsWorkerType[t] = data.Units[t].IsWorker;
        TrainsArmy = new bool[data.Buildings.Length];
        for (int t = 0; t < data.Units.Length; t++)
        {
            UnitDef u = data.Units[t];
            if (!u.IsWorker && !u.IsSummonedSlot && (uint)u.TrainedAtTypeId < (uint)TrainsArmy.Length) TrainsArmy[u.TrainedAtTypeId] = true;
        }
        DoneOfType = new int[data.Buildings.Length];
        NewestDoneStep = new int[data.Buildings.Length];
        HeldOfType = new int[data.Buildings.Length];
        TownHallCell = -1; // no hall seen yet: nothing to rebuild (LostHallCell)
        RampTops = MilitaryManager.RampTops(view);
        FocusSlots = new int[view.UnitSlots];
        FocusPoints = new Vector2[view.UnitSlots];
        FocusReach2 = new float[view.UnitSlots];
        FocusNext = new int[view.UnitSlots];
        // The bucket side: at least the reach (a fighter in reach is then in the 3 x 3 buckets round a point), at least
        // MilitaryManager.MinFocusBucket so a small reach on a big map stays a small grid.
        FocusBucket = Math.Max(Rules.FocusReach, MilitaryManager.MinFocusBucket);
        FocusColumns = Math.Max(1, (int)MathF.Ceiling(view.MapWidth * MapConstants.CellSize / FocusBucket));
        FocusHeads = new int[FocusColumns * Math.Max(1, (int)MathF.Ceiling(view.MapHeight * MapConstants.CellSize / FocusBucket))];
        ClearReserve();
    }

    /// <summary>The player it plays.</summary>
    internal int Player { get; }

    /// <summary>The faction it plays.</summary>
    internal int Faction { get; }

    /// <summary>Ticks between thinks (its difficulty's <c>thinkInterval</c>): it thinks when the tick number is a multiple.</summary>
    internal int ThinkTicks { get; }

    /// <summary>Set by <see cref="TryBuild"/> when it could pay but its ring search ran and found no anchor (BUG-0791; not at the cell-free test, BUG-0910); the caller clears it.</summary>
    internal bool NoSiteFound;

    /// <summary>Site searches run (<see cref="FindSite"/> past its can-place-anywhere test), for tests and the cost probes.</summary>
    internal int SiteSearches { get; private set; }

    /// <summary>Its window on the match.</summary>
    internal PlayerView View { get; }

    /// <summary>The match's data (load-time, read-only).</summary>
    internal GameData Data { get; }

    /// <summary>Its faction's <c>ai.json</c>.</summary>
    internal AiDef Def { get; }

    /// <summary>M5-8a: the index in <see cref="AiDef.Openings"/> of the opening it plays, picked at construction (<see cref="PickOpening"/>).</summary>
    internal int OpeningIndex { get; }

    /// <summary>M5-8a: the opening it plays (build order, compositions, attack thresholds); the managers read it, never <see cref="Def"/>'s list.</summary>
    internal AiOpening Opening { get; }

    /// <summary>
    /// M7-9 (Request 59): the build order it plays, its difficulty's own entry in the opening's <c>buildOrders</c> else the
    /// opening's <c>buildOrder</c> (the opening's <c>BuildOrderFor</c>), resolved at construction. The executor, the
    /// rebuild rule, the reserved step and the <see cref="Blackboard"/>'s step arrays all index this list.
    /// </summary>
    internal System.Collections.Immutable.ImmutableArray<AiStep> Steps { get; }

    /// <summary>
    /// M5-8a: the opening an AI at <paramref name="difficulty"/> plays among <paramref name="count"/>: Easy always the first
    /// (a learner meets the same game every time); Normal and Hard one uniform draw from the AI's own stream, the first draw it
    /// makes, so the pick follows from the seed (a replay or a save rebuilds it) and moves no hashed stream.
    /// </summary>
    internal static int PickOpening(int count, AiDifficulty difficulty, ref SimRng rng)
    {
        if (count < 1) throw new ArgumentException("an AI needs at least one opening", nameof(count));
        return difficulty == AiDifficulty.Easy ? 0 : rng.NextInt(0, count);
    }

    /// <summary>Its difficulty's knobs.</summary>
    internal AiDifficultyDef Knobs { get; }

    /// <summary>The generic AI tunables (<c>rules.json</c> <c>ai</c>).</summary>
    internal AiRulesDef Rules { get; }

    /// <summary>Its bookkeeping.</summary>
    internal Blackboard Board { get; }

    /// <summary>Its own random stream (seed and player; M5-3's managers draw from it). Not the world's: drawing moves no hashed stream.</summary>
    internal ref SimRng Rng => ref _rng;

    /// <summary>Thinks completed (for tests and tooling).</summary>
    internal int Thinks { get; private set; }

    /// <summary>Commands it has had accepted at the door (for tests and tooling).</summary>
    internal int CommandsSent { get; private set; }

    /// <summary>M5-4g test seam: called at the end of every think, before the think's scratch reserve is cleared. Null in a match.</summary>
    internal Action<AiPlayer>? ThoughtForTests { get; set; }

    /// <summary>Test seam: told of every command accepted at the door, stamped with the tick it applies in. Null in a match.</summary>
    internal Action<Command>? SentForTests { get; set; }

    // ---------- the census, rebuilt at the start of every think ----------

    /// <summary>The tick number of the current think.</summary>
    internal int Now { get; private set; }

    /// <summary>Per unit type, the player's live units.</summary>
    internal int[] Live { get; }

    /// <summary>Per unit type, the units in the player's queues (the head in progress included).</summary>
    internal int[] Queued { get; }

    /// <summary>
    /// M6-SH3 (BUG-1857): the half-pop of the worker items in the player's queues that have not started (a head whose progress is
    /// 0, or any item behind a head): a unit's population is reserved only when its item starts, so the worker floor's room test
    /// adds this to the population in use. Census scratch, recounted every think; not saved.
    /// </summary>
    internal int WaitingWorkerHalfPop { get; private set; }

    // M8-4 (Request 56 G4): per unit type with a limit, the units this think's Trains will add (spawnCount each) and the think
    // they were sent at. A Train applies the tick after its think and a seat thinks again at least a tick later, so only this
    // think's sends are missing from the world's count. Scratch keyed by the think's tick: not saved, not hashed.
    private readonly int[] _limitSent, _limitSentAt;

    /// <summary>
    /// M8-4 (Request 56 G4): whether one more item of <paramref name="unitType"/> would pass its <c>maxAlive</c>: the player's
    /// count (<see cref="PlayerView.UnitLimit"/>) plus this think's Trains of the type plus one item's <c>spawnCount</c>. False
    /// for a type without a limit (one compare). Production skips such a type; a build-order train step on it is done unsent.
    /// </summary>
    internal bool AtUnitLimit(int unitType)
    {
        if ((uint)unitType >= (uint)Data.Units.Length) return false;
        UnitDef def = Data.Units[unitType];
        if (def.MaxAlive == 0 || !View.UnitLimit(unitType, out int count, out int limit)) return false;
        int sent = _limitSentAt[unitType] == Now ? _limitSent[unitType] : 0;
        return count + sent + def.SpawnCount > limit;
    }

    /// <summary>Per unit type, whether it is a worker (<see cref="UnitSlot.Worker"/>).</summary>
    internal bool[] IsWorkerType { get; }

    /// <summary>
    /// M6-SH4 (BUG-1933): per building type, whether it trains a unit that is not a worker and not of the summoned slot (a
    /// unit type whose <see cref="UnitDef.TrainedAtTypeId"/> names it). Built once at construction from the data.
    /// </summary>
    internal bool[] TrainsArmy { get; }

    /// <summary>
    /// M6-SH4 (BUG-1933, docs/01 2026-11-29 (b) (1)): whether the forced reserve's "when" holds this think: the seat has sent
    /// at least one attack (<see cref="Blackboard.WavesStarted"/>), has a live worker, and no own building, finished or a
    /// site, of a type that trains a non-worker, non-summoned unit (<see cref="TrainsArmy"/>). From this think's census.
    /// </summary>
    internal bool ForcedReserveDue()
    {
        if (ForcedReserveOffForTests || Board.WavesStarted <= 0 || WorkerCount == 0) return false;
        for (int k = 0; k < OwnBuildingCount; k++)
            if (TrainsArmy[OwnBuildingTypes[k]]) return false;
        return true;
    }

    /// <summary>Test seam (M6-SH4): with it set the forced reserve never holds, so the seat plays exactly as before it (criterion 2's twin). False in a match.</summary>
    internal bool ForcedReserveOffForTests { get; set; }

    /// <summary>The player's live workers' unit slots, slot order (first <see cref="WorkerCount"/>).</summary>
    internal int[] WorkerSlots { get; }

    /// <summary>How many live workers the player has.</summary>
    internal int WorkerCount { get; private set; }

    /// <summary>M5-3: the player's live non-worker units' unit slots, slot order (first <see cref="ArmyCount"/>).</summary>
    internal int[] ArmySlots { get; }

    /// <summary>How many live non-worker units the player has.</summary>
    internal int ArmyCount { get; private set; }

    /// <summary>M5-3 (BUG-0574): whether the player has a finished drop-off building.</summary>
    internal bool HasDropOff { get; private set; }

    /// <summary>
    /// M6-SH3 (BUG-1852): <see cref="HasDropOff"/> as the last think's census found it (the think that sent the Gathers judged
    /// now). Taken from the saved <see cref="HasDropOff"/> at the start of the census, so nothing new is saved.
    /// </summary>
    internal bool HadDropOff { get; private set; }

    /// <summary>The player's buildings (sites included), slot order (first <see cref="OwnBuildingCount"/>): slot, type, anchor and whether a site.</summary>
    internal int[] OwnBuildingSlots { get; }

    /// <summary>See <see cref="OwnBuildingSlots"/>.</summary>
    internal int[] OwnBuildingTypes { get; }

    /// <summary>See <see cref="OwnBuildingSlots"/>.</summary>
    internal int[] OwnBuildingCells { get; }

    /// <summary>See <see cref="OwnBuildingSlots"/>.</summary>
    internal bool[] OwnBuildingSites { get; }

    /// <summary>How many buildings the player has.</summary>
    internal int OwnBuildingCount { get; private set; }

    /// <summary>M5-4b: whether the player has a building, and <see cref="HallPoint"/> is its hall's centre (<see cref="TryHallPoint"/>).</summary>
    internal bool HasHall { get; private set; }

    /// <summary>See <see cref="HasHall"/>.</summary>
    internal Vector2 HallPoint { get; private set; }

    /// <summary>M5-4b: the enemy non-worker units seen this think within <c>ai.defendRadius</c> of <see cref="HallPoint"/>, and their centroid (m).</summary>
    internal int IntruderCount { get; private set; }

    /// <summary>See <see cref="IntruderCount"/>.</summary>
    internal Vector2 IntruderCentroid { get; private set; }

    /// <summary>M5-4f: the intruders' worth, the sum of their types' per-unit gold + wood (<see cref="UnitDef.UnitWorth"/>: a pack unit its share of the item, M7-3).</summary>
    internal int IntruderWorth { get; private set; }

    /// <summary>M5-4f: the building slot of the building <see cref="HallPoint"/> is the centre of (-1 with none).</summary>
    internal int HallSlot { get; private set; }

    /// <summary>
    /// M5-4b: whether own worker slot <paramref name="slot"/> (generation <paramref name="generation"/>) was sent fleeing during
    /// the threat in force, at most <c>ai.defendFor</c> ago (BUG-0671: a threat that never ends doesn't idle it for good): no
    /// other manager orders it.
    /// </summary>
    internal bool IsFleeing(int slot, int generation) =>
        Board.FledGeneration[slot] == generation && Now - Board.FledAt[slot] <= Rules.DefendForTicks;

    /// <summary>
    /// The player's Town Hall the AI builds round: its first finished one, else its first site; negative for none. M5-4d
    /// slice 2: with none, it keeps the anchor of the last hall the census saw as <c>-(anchor + 2)</c> (-1: none ever seen),
    /// read through <see cref="LostHallCell"/>. Why in this field: it is saved already (<c>AIST</c>), so a seat that lost its
    /// hall remembers where it stood across a save with no new field and no format bump; every other reader asks only
    /// whether it is negative.
    /// </summary>
    internal int TownHallCell { get; private set; }

    /// <summary>M5-4d slice 2: with no Town Hall, the anchor of the last one the player had (razed, or a site cancelled); -1 with a hall or none ever seen.</summary>
    internal int LostHallCell => TownHallCell <= -2 ? -TownHallCell - 2 : -1;

    /// <summary>M5-4d slice 2: scratch of the executor's rebuild scan, per building type: done <c>build</c> steps, the newest of them, own buildings held (sites included).</summary>
    internal int[] DoneOfType { get; }

    /// <summary>See <see cref="DoneOfType"/>.</summary>
    internal int[] NewestDoneStep { get; }

    /// <summary>See <see cref="DoneOfType"/>.</summary>
    internal int[] HeldOfType { get; }

    /// <summary>M5-4d slice 2: the map's ramp tops in row order (<see cref="MilitaryManager.RampTops"/>; static terrain, listed at construction).</summary>
    internal int[] RampTops { get; }

    /// <summary>
    /// M5-4c slice 2 (<c>focusFire</c>): the enemy unit this think's focus pass picked (<see cref="MilitaryManager"/>), default
    /// for none. Think scratch, as the reserve: cleared at a think's start and end (<see cref="ThoughtForTests"/> sees it), so
    /// between thinks a seat holds none and a loaded seat equals the saved one with nothing stored.
    /// </summary>
    internal EntityHandle FocusTarget { get; set; }

    /// <summary>M5-4c slice 2: the focus pass's fighters (unit slots and positions), first entries only, cleared after the pass.</summary>
    internal int[] FocusSlots { get; }

    /// <summary>See <see cref="FocusSlots"/>.</summary>
    internal Vector2[] FocusPoints { get; }

    /// <summary>
    /// BUG-1121: see <see cref="FocusSlots"/>: each fighter's own focus reach, squared (its attack's range + its radius + a
    /// cell, at most <c>ai.focusReach</c>).
    /// </summary>
    internal float[] FocusReach2 { get; }

    /// <summary>
    /// M5-4c slice 2: the focus pass's bucket grid of its fighters: per bucket (<see cref="FocusBucket"/> m square, row
    /// order, <see cref="FocusColumns"/> a row) the first fighter's index + 1 (0: none), and per fighter the next one's in
    /// its bucket (<see cref="FocusNext"/>). Built and emptied within the pass, so all zero between thinks.
    /// </summary>
    internal int[] FocusHeads { get; }

    /// <summary>See <see cref="FocusHeads"/>.</summary>
    internal int[] FocusNext { get; }

    /// <summary>See <see cref="FocusHeads"/>: the bucket side (m).</summary>
    internal float FocusBucket { get; }

    /// <summary>See <see cref="FocusHeads"/>: buckets a row.</summary>
    internal int FocusColumns { get; }

    /// <summary>The faction's Town Hall, House and Camp building types (-1 when the data has none).</summary>
    internal int TownHallType { get; }

    /// <summary>See <see cref="TownHallType"/>.</summary>
    internal int HouseType { get; }

    /// <summary>See <see cref="TownHallType"/>.</summary>
    internal int CampType { get; }

    /// <summary>M5-9b: the faction's cheapest drop-off building that costs no gold (<see cref="FarExpansion.GoldFreeDropOff"/>), -1 for none.</summary>
    internal int DepotType { get; }

    /// <summary>Gold and wood left this think after the commands sent so far (the view's amounts at its start).</summary>
    internal int Gold { get; private set; }

    /// <summary>See <see cref="Gold"/>.</summary>
    internal int Wood { get; private set; }

    /// <summary>
    /// BUG-1050: the match's starting-resources preset's <c>aiSpendAbove</c> (gold + wood; set by the sim from
    /// <see cref="SimConfig.StartingPreset"/>, configuration, not state); 0 (<c>standard</c>) turns the spend-down rule off.
    /// </summary>
    internal int SpendAbove { get; init; }

    /// <summary>
    /// BUG-1050: whether the AI spends down this think: the rule is on and what is left (gold + wood, after the commands sent
    /// so far) is above <see cref="SpendAbove"/>. Then the build order pulls its next time-triggered step due early
    /// (<see cref="BuildOrderExecutor"/>), production trains at every producer (<see cref="ProductionManager"/>), and the
    /// gatherers lean toward the kind the bank holds less of (<see cref="WantedGoldShare()"/>). With the rule off this is
    /// never true, so a <c>standard</c> match plays exactly as before the rule.
    /// </summary>
    internal bool SpendingDown => SpendAbove > 0 && Gold + Wood > SpendAbove;

    /// <summary>Whether the build-order executor sent a command this think (the production manager then waits).</summary>
    internal bool ExecutorSent { get; set; }

    // ---------- M5-4g: the reserve, think scratch set by the executor (docs/03 "Implementation (M5-4g)") ----------

    /// <summary>
    /// M5-4g: the index in the build order of this think's reserved step (<see cref="BuildOrderExecutor"/>), -1 for none
    /// (M5-4d slice 2: also while the reserve is the Town Hall rebuild's, <see cref="HallReserved"/>).
    /// Set during a think only: cleared at its start and its end (<see cref="ThoughtForTests"/> sees it).
    /// </summary>
    internal int ReserveStep { get; private set; }

    /// <summary>
    /// M5-4d slice 2: whether this think's reserve (<see cref="ReserveGold"/> / <see cref="ReserveWood"/>) is the Town Hall
    /// rebuild's (<see cref="BuildOrderExecutor.HallFirst"/>), not a step's (<see cref="ReserveStep"/> stays -1). Think scratch, as the reserve.
    /// </summary>
    internal bool HallReserved { get; private set; }

    /// <summary>
    /// M6-SH4 (BUG-1933): whether this think's reserved step was named by the forced reserve (<see cref="ForcedReserveDue"/>,
    /// <see cref="BuildOrderExecutor"/>), whatever <see cref="MayReserve"/> said. Then the other build steps, the expand step
    /// and the economy's own house pay only above the reserve (<see cref="CanAffordAboveReserve"/>); an ordinary reserve
    /// holds no build. Think scratch, as the reserve.
    /// </summary>
    internal bool ForcedReserve { get; private set; }

    /// <summary>M5-4g: the gold and wood the reserved step costs, a kind with no known node left out (0 / 0 with no reserved step).</summary>
    internal int ReserveGold { get; private set; }

    /// <summary>See <see cref="ReserveGold"/>.</summary>
    internal int ReserveWood { get; private set; }

    /// <summary>M5-4g: whether the reserved step was short of gold (wood) when named, a kind with no known node never.</summary>
    internal bool ReserveShortGold { get; private set; }

    /// <summary>See <see cref="ReserveShortGold"/>.</summary>
    internal bool ReserveShortWood { get; private set; }

    /// <summary>
    /// M6-S15 C (BUG-1890): whether the seat could ever pay this think's reserved cost in full: each kind the bank lacks has a
    /// node it knows and may gather (<see cref="KnowsNode"/>) and the seat has somewhere to deliver it (a finished drop-off of
    /// its own, or a drop-off site); false with no reserve. Only a fillable reserve holds production's
    /// fall-back buys (<see cref="ProductionManager"/>). Think scratch, as the reserve.
    /// </summary>
    internal bool ReserveFillable { get; private set; }

    /// <summary>
    /// M5-4g (BUG-1021, BUG-1025): whether the build order may name a reserved step this think: while the base is not
    /// defended and the army is at least <c>ai.reserveArmyShare</c> of the opening's wave in both the wave's measures, its
    /// half-pop (<c>attack.minArmyPop</c>) and its gold + wood (<c>attack.minArmyCost</c>), each times the difficulty's
    /// <c>waveSizeMultiplier</c>. Otherwise army production spends first, as before M5-4g: a reserve held from the start cost
    /// a quarter of the sides their first wave, and one held for good after the first wave (fix round 1) starved the
    /// follow-up waves and the defense. M7-6 (Request 52): the seat's own opening's <c>attack.reserveArmyShare</c> when its
    /// file carries one, so one faction's opening can save earlier without moving its opponent's gate.
    /// </summary>
    internal bool MayReserve()
    {
        if (Board.Defending) return false;
        float share = (Opening.ReserveArmyShare ?? Rules.ReserveArmyShare) * Knobs.WaveSizeMultiplier;
        ArmySize(out int half, out int cost);
        return half >= share * Opening.AttackMinHalfPop && cost >= share * Opening.AttackMinCost;
    }

    /// <summary>The half-pop and the gold + wood worth (<see cref="UnitDef.UnitWorth"/>, M7-3) of the player's live non-worker units, from this think's census (<see cref="Live"/>).</summary>
    internal void ArmySize(out int half, out int cost)
    {
        half = cost = 0;
        for (int t = 0; t < Live.Length; t++)
        {
            if (IsWorkerType[t] || Live[t] == 0) continue;
            UnitDef def = Data.Units[t];
            half += Live[t] * def.HalfPop;
            cost += Live[t] * def.UnitWorth; // M7-3 (BUG-1168): a pack unit counts its share of the item
        }
    }

    private void ClearReserve()
    {
        ReserveStep = -1;
        ReserveGold = ReserveWood = 0;
        ReserveShortGold = ReserveShortWood = false;
        ReserveFillable = false;
        HallReserved = false;
        ForcedReserve = false;
        _knowsGold = _knowsWood = 0;
        _reachLifted = 0;
    }

    /// <summary>
    /// M6-SH4 (BUG-1933): names step <paramref name="step"/> the think's reserved step for the forced reserve
    /// (<see cref="ForcedReserve"/>); the reserve itself as <see cref="SetReserve"/> sets it (the no-node guard included).
    /// </summary>
    internal void SetForcedReserve(int step, int gold, int wood)
    {
        SetReserve(step, gold, wood);
        ForcedReserve = true;
    }

    /// <summary>
    /// M6-SH4: the forced reserve's step was paid this think (its Build sent): the reserve is let go for the rest of the think,
    /// so the steps after it, the house and production spend from the whole bank (the next think's census sees the site).
    /// The per-think node caches are kept.
    /// </summary>
    internal void ReleaseForcedReserve()
    {
        ReserveStep = -1;
        ReserveGold = ReserveWood = 0;
        ReserveShortGold = ReserveShortWood = false;
        ReserveFillable = false;
        ForcedReserve = false;
    }

    // KnowsNode's answers this think (0 not walked yet, 1 yes, 2 no): BUG-1023 asks it for every candidate step, and the
    // answer can't change within a think (the defense, which sets the flee ring, runs before the executor).
    private byte _knowsGold, _knowsWood;

    /// <summary>
    /// M5-4g: names step <paramref name="step"/> (costing <paramref name="gold"/> / <paramref name="wood"/>, more than is left
    /// now) the think's reserved step. The no-node guard: a kind the player knows no node of that a gatherer could be sent
    /// to (<see cref="KnowsNode"/>) drops out of the reserve, since no gathering would ever fill it.
    /// </summary>
    internal void SetReserve(int step, int gold, int wood)
    {
        bool goldKnown = gold == 0 || KnowsNode(ResourceKind.Gold), woodKnown = wood == 0 || KnowsNode(ResourceKind.Wood);
        ReserveStep = step;
        ReserveGold = goldKnown ? gold : 0;
        ReserveWood = woodKnown ? wood : 0;
        ReserveShortGold = goldKnown && Gold < gold;
        ReserveShortWood = woodKnown && Wood < wood;
        // M6-S15 C: income can reach the cost only with a node to gather and somewhere to deliver (a finished drop-off of its
        // own, or one being built); a seat with neither has no income at all, so its reserve can never be filled.
        bool income = HasDropOff || HasDropOffSite();
        ReserveFillable = (Gold >= gold || goldKnown && income) && (Wood >= wood || woodKnown && income);
    }

    /// <summary>
    /// M6-S15: whether a drop-off building of the seat's stands as a site (this think's census) that counts as somewhere to
    /// deliver. M6-SH4 B (BUG-1970, docs/01 2026-11-29 (b) (2)): not one whose joins are spent with no rise in its hit points
    /// (<see cref="SiteSpent"/>); the economy still sends a worker to it every few thinks (M6-S16 C).
    /// </summary>
    internal bool HasDropOffSite()
    {
        for (int k = 0; k < OwnBuildingCount; k++)
            if (OwnBuildingSites[k] && Data.Buildings[OwnBuildingTypes[k]].DropOff && !SiteSpent(OwnBuildingSlots[k])) return true;
        return false;
    }

    /// <summary>
    /// M6-SH4 B (BUG-1970): whether own site <paramref name="slot"/> has had <see cref="EconomyManager.MaxJoins"/> joins or more
    /// (<see cref="Blackboard.SiteJoins"/>, for this site's generation) and its hit points have not risen since the last one
    /// (<see cref="Blackboard.SiteJoinHp"/>): no worker has got to it. Read from the board as the last economy pass left it.
    /// </summary>
    internal bool SiteSpent(int slot) =>
        Board.SiteJoins[slot] >= EconomyManager.MaxJoins && View.TryGetBuilding(slot, out SeenBuilding b)
        && b.Handle.Generation == Board.SiteGeneration[slot] && b.Hp <= Board.SiteJoinHp[slot];

    /// <summary>M5-4d slice 2: the think's reserve is the Town Hall rebuild's cost (<see cref="HallReserved"/>; the no-node guard as <see cref="SetReserve"/>'s).</summary>
    internal void SetHallReserve(int gold, int wood)
    {
        SetReserve(-1, gold, wood);
        HallReserved = true;
    }

    /// <summary>
    /// M5-4g: whether the player knows a node of <paramref name="kind"/> the economy could send a worker to: one its
    /// gatherers' search would take (not marked dropped, not within <c>ai.workerFleeRadius</c> of the defense point while
    /// the base is defended, and M6-S5 in the gather reach until it lifts: <see cref="InGatherReach"/>).
    /// Walked once a think per kind.
    /// </summary>
    internal bool KnowsNode(ResourceKind kind)
    {
        ref byte known = ref kind == ResourceKind.Gold ? ref _knowsGold : ref _knowsWood;
        if (known == 0) known = WalkForNode(kind) ? (byte)1 : (byte)2;
        return known == 1;
    }

    private bool WalkForNode(ResourceKind kind)
    {
        float flee = Board.Defending ? Rules.WorkerFleeRadius * Rules.WorkerFleeRadius : -1f;
        int s = -1;
        while (View.NextResource(ref s, out SeenResource node))
        {
            if (Data.Resources[node.TypeId].Resource != kind || Board.NodeDropped[s] == node.Handle.Generation) continue;
            Vector2 centre = NodeCentre(node.TypeId, node.Cell);
            if (Vector2.DistanceSquared(centre, Board.DefensePoint) <= flee || !InGatherReach(centre)) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// M6-S5 (BUG-1045), M6-S7 (BUG-1047 / 1048): whether a node centred at <paramref name="centre"/> (m) is one the economy
    /// may send a gatherer to, as far as distance goes: one within <c>ai.gatherReach</c> of an own finished drop-off, or any
    /// once the reach has lifted (<see cref="ReachLifted"/>: home has been looked at) or while the player has no finished
    /// drop-off (no anchor to measure from). A node farther counts as unknown, so a seat that knows a forest only through an
    /// ally's eyes (or a raider's) doesn't walk its wood gatherers across the map before it has looked near home. One
    /// distance compare per own building; allocates nothing.
    /// </summary>
    internal bool InGatherReach(Vector2 centre)
    {
        if (!HasDropOff || ReachLifted()) return true;
        float reach = Rules.GatherReach * Rules.GatherReach;
        for (int k = 0; k < OwnBuildingCount; k++)
        {
            if (OwnBuildingSites[k] || !Data.Buildings[OwnBuildingTypes[k]].DropOff) continue;
            if (Vector2.DistanceSquared(BuildingCentre(OwnBuildingTypes[k], OwnBuildingCells[k]), centre) <= reach) return true;
        }
        return false;
    }

    // ReachLifted's answer this think (0 not walked yet, 1 yes, 2 no): asked for every node the gatherers' search looks at,
    // and the fog it reads changes only between thinks. Cleared with the reserve, so between thinks a seat holds none (the
    // AIST layout is unchanged and a loaded seat equals the saved one).
    private byte _reachLifted;

    /// <summary>
    /// M6-S7 (BUG-1047 / 1048, docs/01 2026-11-05): whether the gather reach has lifted: every point of the scout's head ring
    /// (the 8 compass points <c>ai.scoutRadius</c> round the hall, <see cref="ScoutManager.HeadRingSeen"/>) has been seen by the
    /// player's sight (explored, the team's with shared vision) or marked visited by the scout: home has been looked at. Or
    /// the scout's sweep has ended with the scout alive (<see cref="Blackboard.ScoutPhase"/> 2: it found a forest and a mine
    /// near home and an enemy building, or walked every point), as in M6-S5, so the reach never lifts later than it did then.
    /// Not the scout's death: a scout lost before the ring was seen is replaced and the reach holds (phase 2 then comes only
    /// from a death after the ring was seen). Walked once a think.
    /// </summary>
    internal bool ReachLifted()
    {
        if (Board.ScoutPhase == 2) return true;
        if (_reachLifted == 0) _reachLifted = ScoutManager.HeadRingSeen(this) ? (byte)1 : (byte)2;
        return _reachLifted == 1;
    }

    /// <summary>
    /// M5-4g: the share of gatherers the economy wants on gold: <c>ai.goldShare</c>, plus <c>ai.reserveShift</c> while the
    /// reserved step is short of gold only, minus it while short of wood only, clamped to 0-1. BUG-1050: with no reserved step
    /// short, while spending down (<see cref="SpendingDown"/>) it shifts the same way toward the kind the bank holds less of
    /// (a <c>high</c> Malazan side otherwise piled 450-750 wood with its gold at 10-60: its units cost mostly gold).
    /// </summary>
    internal float WantedGoldShare()
    {
        bool shortGold = ReserveShortGold, shortWood = ReserveShortWood;
        if (!shortGold && !shortWood && SpendingDown)
        {
            shortGold = Gold < Wood;
            shortWood = Wood < Gold;
        }
        return WantedGoldShare(Rules.GoldShare, Rules.ReserveShift, shortGold, shortWood);
    }

    /// <summary>See <see cref="WantedGoldShare()"/>: <paramref name="goldShare"/> moved by <paramref name="shift"/> toward the one kind short, clamped to 0-1.</summary>
    internal static float WantedGoldShare(float goldShare, float shift, bool shortGold, bool shortWood)
    {
        float share = goldShare;
        if (shortGold && !shortWood) share += shift;
        else if (shortWood && !shortGold) share -= shift;
        return Math.Clamp(share, 0f, 1f);
    }

    /// <summary>
    /// One think if the tick number is a multiple of <see cref="ThinkTicks"/>, at the start of the tick before phase 1 (the
    /// sim calls it every tick for each AI seat in player order); true when it thought.
    /// </summary>
    internal bool Think()
    {
        int now = View.TickNumber;
        if (now % ThinkTicks != 0) return false;
        Now = now;
        Gold = View.Gold;
        Wood = View.Wood;
        ExecutorSent = false;
        ClearReserve();
        FocusTarget = default;
        _queueFull = false;
        _plannedCount = 0;
        Census();
        DefenseManager.Run(this); // M5-4b: first, docs/02's priority
        BuildOrderExecutor.Run(this);
        FarExpansion.Run(this); // M5-9b: after the build order (its hall rebuild and reserve first), before the scout
        ScoutManager.Run(this);
        EconomyManager.Run(this);
        ScoutManager.Rescout(this); // M6-S12 (BUG-1460): after the economy, so only a worker it left idle goes
        ProductionManager.Run(this);
        MilitaryManager.Run(this);
        AbilityManager.Run(this); // M5-4c: last (docs/03 "AI architecture")
        Thinks++;
        ThoughtForTests?.Invoke(this);
        // M5-4g: the reserve lives for the think only, so between thinks (where a save is taken) a seat holds none and a
        // loaded seat equals the saved one with nothing stored (the AIST layout is unchanged). M5-4c slice 2: the focus too.
        ClearReserve();
        FocusTarget = default;
        Array.Clear(CounterShare); // M5-9a: think scratch, as the reserve
        WaitingWorkerHalfPop = 0; // M6-SH3 (BUG-1857): think scratch too, so a loaded seat equals the saved one
        HadDropOff = false; // M6-SH3 (BUG-1852): likewise
        return true;
    }

    private void Census()
    {
        Array.Clear(Live);
        Array.Clear(Queued);
        WaitingWorkerHalfPop = 0;
        WorkerCount = 0;
        ArmyCount = 0;
        OwnBuildingCount = 0;
        // M5-4d slice 2: a hall seen last think is remembered (LostHallCell) until the buildings' pass finds one again.
        if (TownHallCell >= 0) TownHallCell = -TownHallCell - 2;
        HadDropOff = HasDropOff; // M6-SH3 (BUG-1852)
        HasDropOff = false;
        IntruderCount = 0;
        IntruderWorth = 0;
        // M5-4b: the buildings first, so the units' pass knows the hall (the intruders are counted round it).
        Buildings();
        bool hadHall = HasHall;
        Vector2 hallBefore = HallPoint;
        HasHall = TryHallPoint(out Vector2 hall, out int hallSlot);
        HallPoint = hall;
        // M6-SH3 (Q7, docs/01 2026-11-27 first row (3)): the kept rally point (MilitaryManager's fall-back, laid on the old
        // hall's line) is forgotten when the hall point changes: kept across the move it stood 4.5 m from the new hall (QA's
        // survey). HasHall and HallPoint are saved, so the comparison holds across a load.
        if (Board.HasRallyKept && (HasHall != hadHall || hall != hallBefore))
        {
            Board.HasRallyKept = false;
            Board.RallyKept = Vector2.Zero;
        }
        HallSlot = hallSlot;
        float defend = Rules.DefendRadius * Rules.DefendRadius;
        int s = -1, enemies = 0;
        Vector2 sum = Vector2.Zero, intruders = Vector2.Zero;
        // M5-4d: the last enemy unit seen, workers too: the one nearest the hunt's target while hunting (the chase stays on
        // what it follows), else nearest the hall (slot order on ties).
        bool hunting = Board.WaveActive && Board.Hunting;
        Vector2 from = hunting ? Board.WaveTargetPoint : HasHall ? hall : MapSize * 0.5f, sighted = default;
        float nearest = float.MaxValue;
        while (View.NextUnit(ref s, out SeenUnit u))
        {
            if (u.Owner != Player)
            {
                // The enemy memory: the enemy army seen this think (workers aside). M6-S4: an ally's units are neither the
                // enemy army nor intruders (no defense against them).
                if (!View.IsEnemy(u.Owner)) continue;
                bool worker = IsWorkerType[u.TypeId];
                bool intruder = !worker && HasHall && Vector2.DistanceSquared(u.Position, hall) <= defend;
                // M6-S16 B (BUG-1932, docs/01 2026-11-28 (d) (3)): while hunting, an enemy soldier inside the defend radius
                // is the base defense's to answer, not the hunt's sighting (the hunt kept walking home after every raid).
                // Workers anywhere, units outside the radius and a seat with no hall are as before.
                float d = Vector2.DistanceSquared(u.Position, from);
                if (d < nearest && !(hunting && intruder))
                {
                    nearest = d;
                    sighted = u.Position;
                }
                if (worker) continue;
                enemies++;
                // M5-9a: the counter memory's sighting. M8-6 (Request 56 G6): seven slots wide; a summoned-slot unit is not counted.
                int seenSlot = (int)Data.Units[u.TypeId].Slot;
                if ((uint)seenSlot < (uint)Blackboard.SlotCount) _slotSeen[seenSlot]++;
                sum += u.Position;
                if (intruder)
                {
                    IntruderCount++;
                    intruders += u.Position;
                    UnitDef def = Data.Units[u.TypeId];
                    IntruderWorth += def.UnitWorth;
                }
                continue;
            }
            Live[u.TypeId]++;
            if (IsWorkerType[u.TypeId]) WorkerSlots[WorkerCount++] = s;
            else ArmySlots[ArmyCount++] = s;
        }
        if (nearest < float.MaxValue)
        {
            Board.EnemyUnitPoint = sighted;
            Board.EnemyUnitTick = Now;
        }
        if (enemies > 0)
        {
            Board.EnemyArmyCentroid = sum / enemies;
            Board.EnemyArmyCount = enemies;
            Board.EnemyArmyTick = Now;
        }
        IntruderCentroid = IntruderCount > 0 ? intruders / IntruderCount : default;
        UpdateCounterMemory();
        _censusGoldWalk = 0;
        UpdateStarved(); // M5-9a round 2: after the memory, from this census (no new pass over the units)
        UpdateFarArm(); // M5-9b: after the starved check, sharing its gold walk
        _censusGoldWalk = 0; // the census's only: a Starved() asked between thinks walks afresh
    }

    // ---------- M5-9b (BUG-1068 (a)): the far expansion's arm ----------

    // The census's answer to "a gold node it may gather is known" (0 not walked, 1 yes, 2 no): the starved check and the far
    // expansion's arm ask it in the same census, before this think's defense, so one walk serves both.
    private byte _censusGoldWalk;

    private bool CensusKnowsGold()
    {
        if (_censusGoldWalk == 0) _censusGoldWalk = WalkForNode(ResourceKind.Gold) ? (byte)1 : (byte)2;
        return _censusGoldWalk == 1;
    }

    /// <summary>
    /// M5-9b (docs/03 "Implementation (M5-9b)"): arms the far expansion (<see cref="Blackboard.FarPhase"/> to
    /// <see cref="FarExpansion.Armed"/>) on a think whose census finds the seat with a building and a worker, the match not
    /// over, no own worker at gold (<see cref="Gathering"/>), its gold short for production's pick (<see cref="ShortForPick"/>,
    /// the starved check's (i)) and no gold node it may gather known (the walk <see cref="KnowsNode"/> caches). The cheap
    /// tests first. With <c>ai.farExpandReach</c> 0 nothing runs and the phase stays 0. The arm is cleared by
    /// <see cref="FarExpansion"/>, never here.
    /// </summary>
    private void UpdateFarArm()
    {
        if (Rules.FarExpandReach <= 0f || Board.FarPhase != 0 || View.MatchOver || !HasHall || WorkerCount == 0) return;
        if (Gathering(EconomyManager.Gold) || !ShortForPick(out _) || CensusKnowsGold()) return;
        Board.FarPhase = FarExpansion.Armed;
    }

    // ---------- M5-9a round 2 (BUG-1153, BUG-1068 candidate (b)): the starved seat ----------

    /// <summary>
    /// M5-9a round 2: stamps <see cref="Blackboard.StarvedSince"/> on the first starved think (<see cref="Starved"/>) and
    /// clears it on any think that is not, the defended ones included (while the base is defended <see cref="KnowsNode"/>
    /// hides the nodes by the defense point, which must not read as starvation). With <c>ai.starvedWaveAfter</c> 0 nothing
    /// runs and the stamp stays -1, so the seat plays exactly as before the rule.
    /// </summary>
    private void UpdateStarved()
    {
        if (Rules.StarvedWaveAfterTicks <= 0) return;
        if (!Starved()) Board.StarvedSince = -1;
        else if (Board.StarvedSince < 0) Board.StarvedSince = Now;
    }

    /// <summary>
    /// M5-9a round 2: whether the seat's starved stamp is at least <c>ai.starvedWaveAfter</c> old this think: the army then
    /// waves with every free unit whatever the opening's threshold, and hunts with no wave sent before
    /// (<see cref="MilitaryManager"/>). Always false with the knob at 0.
    /// </summary>
    internal bool StarvedWaveDue =>
        Rules.StarvedWaveAfterTicks > 0 && Board.StarvedSince >= 0 && Now - Board.StarvedSince >= Rules.StarvedWaveAfterTicks;

    /// <summary>
    /// M5-9a round 2 (docs/03 "Implementation (M5-9a)"): whether the seat is starved this think, from the census: the base
    /// not defended (last think's defense: this think's runs after the census) and the match not over; (i) it cannot pay now
    /// for the unit production would train next (<see cref="ProductionManager.Pick"/>, which it waits for rather than buy a
    /// cheaper one), or, with no producer free for any entry, for any unit of its current composition (gold or wood short);
    /// (iii) it has at least <c>ai.starvedMinArmy</c> free army units (<see cref="MilitaryManager.Free"/>, the wave's filter);
    /// and (ii) income can never close the gap (BUG-1154): that unit (or, with no pick, every entry) is short of some kind
    /// the seat cannot get, knowing no node of it it may gather and having no own worker at it, or (M6-S16 A, BUG-1935) having
    /// no finished drop-off of its own and no drop-off site to deliver it to (<see cref="CanEverPay"/>). A short kind it can still
    /// gather does not save an entry that is also short of one it cannot. The node walk is <see cref="WalkForNode"/>
    /// uncached: <see cref="KnowsNode"/>'s per-think answer must stay the one the executor reads after this think's defense.
    /// Each kind's availability is walked at most once. Allocates nothing.
    /// </summary>
    internal bool Starved()
    {
        if (Board.Defending || View.MatchOver) return false;
        // (i): the cheap test first, so a seat that can pay walks nothing.
        if (!ShortForPick(out int pick)) return false;
        AiComposition mix = CurrentMix();
        int free = 0;
        for (int k = 0; k < ArmyCount && free < Rules.StarvedMinArmy; k++)
            if (MilitaryManager.Free(this, ArmySlots[k], out _)) free++;
        if (free < Rules.StarvedMinArmy) return false; // (iii)
        // (ii): 0 not walked yet, 1 obtainable, 2 not.
        byte gold = 0, wood = 0;
        if (pick >= 0) return !CanEverPay(pick, ref gold, ref wood);
        for (int k = 0; k < mix.Units.Length; k++)
            if (CanEverPay(mix.Units[k], ref gold, ref wood)) return false;
        return true;
    }

    /// <summary>
    /// M6-S15 C (BUG-1890, docs/01 2026-11-27-1857 (4)): whether production's pick can never be paid for: the seat is short for
    /// it now (<see cref="ShortForPick"/>, <see cref="Starved"/>'s (i)) and income can never close the gap (<see cref="Starved"/>'s
    /// (ii): that unit, or with no pick every entry of the current composition, short of a kind it can neither gather at nor
    /// knows a node of it may gather, or that it could gather but has nowhere to deliver: M6-S16 A, BUG-1935). Not (iii), the army size, and not switched off while the base is defended. Walks the
    /// nodes uncached (the census's gold walk is left as it was found); allocates nothing.
    /// </summary>
    internal bool PickNeverPayable()
    {
        if (!ShortForPick(out int pick)) return false;
        byte census = _censusGoldWalk, gold = 0, wood = 0;
        _censusGoldWalk = 0;
        bool never = true;
        if (pick >= 0) never = !CanEverPay(pick, ref gold, ref wood);
        else
        {
            AiComposition mix = CurrentMix();
            for (int k = 0; k < mix.Units.Length && never; k++)
                if (CanEverPay(mix.Units[k], ref gold, ref wood)) never = false;
        }
        _censusGoldWalk = census;
        return never;
    }

    /// <summary>
    /// M5-9a round 2's (i), split out for M5-9b: whether the seat cannot pay now for the unit production would train next
    /// (<paramref name="pick"/>, <see cref="ProductionManager.Pick"/>), or, with no producer free for any entry (pick -1),
    /// for any unit of its current composition. False with no composition (nothing to be short for).
    /// </summary>
    internal bool ShortForPick(out int pick)
    {
        pick = -1;
        if (Opening.Compositions.Length == 0) return false;
        AiComposition mix = CurrentMix();
        if (mix.Units.Length == 0) return false;
        pick = ProductionManager.Pick(this);
        if (pick >= 0) return !CanPayNow(pick);
        for (int k = 0; k < mix.Units.Length; k++)
            if (CanPayNow(mix.Units[k])) return false;
        return true;
    }

    /// <summary>
    /// M6-S12 (BUG-1460): whether the seat is short for production's pick (<see cref="ShortForPick"/>) and that unit (or, with
    /// no producer free, some unit of its current composition) costs more of <paramref name="kind"/> than it holds: a resource
    /// its army mix needs now. False with no composition.
    /// </summary>
    internal bool PickShortOf(ResourceKind kind)
    {
        if (!ShortForPick(out int pick)) return false;
        if (pick >= 0) return ShortOf(pick, kind);
        AiComposition mix = CurrentMix();
        for (int k = 0; k < mix.Units.Length; k++)
            if (ShortOf(mix.Units[k], kind)) return true;
        return false;
    }

    private bool ShortOf(int type, ResourceKind kind)
    {
        UnitDef def = Data.Units[type];
        return kind == ResourceKind.Gold ? Gold < def.CostGold : Wood < def.CostWood;
    }

    /// <summary>The current age's composition of the picked opening (it has at least one).</summary>
    private AiComposition CurrentMix()
    {
        var compositions = Opening.Compositions;
        return compositions[Math.Clamp(View.Age, 1, compositions.Length) - 1];
    }

    /// <summary>M5-9a round 2: whether the gold and wood held pay for unit type <paramref name="type"/>.</summary>
    private bool CanPayNow(int type)
    {
        UnitDef def = Data.Units[type];
        return Gold >= def.CostGold && Wood >= def.CostWood;
    }

    /// <summary>
    /// M5-9a round 2 (BUG-1154): whether income can close the gap for unit type <paramref name="type"/>: each kind it is short
    /// of is obtainable (an own worker at it, or a node of it known that the seat may gather; M6-S16 A, BUG-1935: either only
    /// while the seat has somewhere to deliver, a finished drop-off of its own or a drop-off site). <paramref name="gold"/> /
    /// <paramref name="wood"/> cache each kind's answer for the think's check (0 not asked, 1 obtainable, 2 not).
    /// </summary>
    private bool CanEverPay(int type, ref byte gold, ref byte wood)
    {
        UnitDef def = Data.Units[type];
        if (Gold < def.CostGold && !Obtainable(EconomyManager.Gold, ResourceKind.Gold, ref gold)) return false;
        return Wood >= def.CostWood || Obtainable(EconomyManager.Wood, ResourceKind.Wood, ref wood);
    }

    private bool Obtainable(byte kind, ResourceKind resource, ref byte known)
    {
        // M6-S16 A (BUG-1935, docs/01 2026-11-28 (d) (2)): one meaning of income, the one SetReserve's ReserveFillable uses: a
        // node to gather and somewhere to deliver. The gate covers both terms: with no drop-off a worker re-sent to the mine
        // every think is "at gold" but never brings any home. M5-9b: the gold walk is the census's shared one
        // (CensusKnowsGold): the same walk, run once.
        if (known == 0)
            known = (HasDropOff || HasDropOffSite())
                && (Gathering(kind) || (resource == ResourceKind.Gold ? CensusKnowsGold() : WalkForNode(resource))) ? (byte)1 : (byte)2;
        return known == 1;
    }

    /// <summary>
    /// M5-9a round 2: whether an own worker is at gathering <paramref name="kind"/> (<see cref="EconomyManager.Gold"/> or
    /// <see cref="EconomyManager.Wood"/>): last sent to that kind (<see cref="Blackboard.GatherKind"/>, its generation) and
    /// the order pending or the worker on its way, at the node or carrying home (not Idle, not Building).
    /// </summary>
    internal bool Gathering(byte kind)
    {
        for (int k = 0; k < WorkerCount; k++)
        {
            int slot = WorkerSlots[k];
            if (!View.TryGetUnit(slot, out SeenUnit u) || Board.UnitGeneration[slot] != u.Handle.Generation
                || (Board.GatherKind[slot] & (EconomyManager.Gold | EconomyManager.Wood)) != kind) continue;
            if (OrderedNotApplied(slot, u.Handle.Generation) || u.State is not (UnitState.Idle or UnitState.Building)) return true;
        }
        return false;
    }

    // ---------- M5-9a: the counter memory and the share each own slot counters ----------

    // The census's count of enemy non-worker units seen this think per UnitSlot: emptied as the memory takes it.
    private readonly int[] _slotSeen = new int[Blackboard.SlotCount];

    /// <summary>
    /// M5-9a: per own <see cref="UnitSlot"/>, the share (0-1) of the remembered enemy (<see cref="FadedSlot"/> summed over the
    /// slots) that the slot counters (<c>rules.json</c> <c>ai.counters</c>); all 0 with nothing remembered. Think scratch:
    /// filled by the census, read by <see cref="ProductionManager"/>, cleared at the think's end (a seat between thinks holds
    /// none, so a loaded seat equals the saved one with nothing stored).
    /// </summary>
    internal float[] CounterShare { get; } = new float[Blackboard.SlotCount];

    /// <summary>
    /// M5-9a: enemy slot <paramref name="slot"/>'s remembered count at <see cref="Now"/>: the sighting's count (<see cref="Blackboard.SeenSlotCount"/>)
    /// x max(0, 1 - its age / <c>ai.counterMemory</c>), so it fades linearly to 0 over the memory; 0 for a slot never seen or
    /// with no memory configured.
    /// </summary>
    internal float FadedSlot(int slot)
    {
        int count = Board.SeenSlotCount[slot];
        if (count == 0 || Rules.CounterMemoryTicks <= 0) return 0f;
        float left = 1f - (float)(Now - Board.SeenSlotTick[slot]) / Rules.CounterMemoryTicks;
        return left > 0f ? count * left : 0f;
    }

    /// <summary>
    /// M5-9a (docs/03 "Implementation (M5-9a)"): a slot seen this think at least as many as its faded value takes the new
    /// sighting (count and tick); a smaller one leaves the fading one. Then <see cref="CounterShare"/> for this think.
    /// </summary>
    private void UpdateCounterMemory()
    {
        float total = 0f;
        for (int e = 0; e < Blackboard.SlotCount; e++)
        {
            int seen = _slotSeen[e];
            _slotSeen[e] = 0;
            if (seen > 0 && seen >= FadedSlot(e))
            {
                Board.SeenSlotCount[e] = seen;
                Board.SeenSlotTick[e] = Now;
            }
            total += FadedSlot(e);
        }
        for (int own = 0; own < Blackboard.SlotCount; own++)
        {
            float countered = 0f;
            if (total > 0f)
                for (int e = 0; e < Blackboard.SlotCount; e++)
                    if (Rules.Counters((UnitSlot)own, (UnitSlot)e)) countered += FadedSlot(e);
            CounterShare[own] = total > 0f ? countered / total : 0f;
        }
    }

    /// <summary>The census's buildings: own ones (sites included) with their queues, the hall, and the known enemy buildings.</summary>
    private void Buildings()
    {
        bool hallFinished = false;
        int known = 0;
        int s = -1;
        while (View.NextBuilding(ref s, out SeenBuilding b))
        {
            if (b.Owner != Player)
            {
                if (View.IsEnemy(b.Owner)) known++; // M6-S4: an ally's building is no enemy building
                continue;
            }
            if (!b.UnderConstruction && Data.Buildings[b.TypeId].DropOff) HasDropOff = true;
            int k = OwnBuildingCount++;
            OwnBuildingSlots[k] = s;
            OwnBuildingTypes[k] = b.TypeId;
            OwnBuildingCells[k] = b.Cell;
            OwnBuildingSites[k] = b.UnderConstruction;
            if (b.TypeId == TownHallType && (TownHallCell < 0 || !hallFinished && !b.UnderConstruction))
            {
                TownHallCell = b.Cell;
                hallFinished = !b.UnderConstruction;
            }
            int n = View.QueueCount(s);
            for (int item = 0; item < n; item++)
            {
                if (!View.TryGetQueueItem(s, item, out int type, out bool isTech) || isTech) continue;
                Queued[type] += Data.Units[type].SpawnCount; // M7-3: a pack is its units
                if (IsWorkerType[type] && (item > 0 || View.QueueProgress(s) == 0)) WaitingWorkerHalfPop += Data.Units[type].ItemHalfPop; // M6-SH3 (BUG-1857)
            }
        }
        s = -1;
        while (View.NextGhost(ref s, out Vision.BuildingGhost g))
            if (IsLiveEnemy(g.Owner)) known++; // BUG-1119: a defeated seat's ghosts are forgotten
        Board.KnownEnemyBuildings = known;
    }

    // ---------- M5-3: the enemy as known, and the base ----------

    /// <summary>Whether own unit slot <paramref name="slot"/> (generation <paramref name="generation"/>) is the scout on its sweep: no other manager orders it.</summary>
    internal bool IsScout(int slot, int generation) =>
        Board.ScoutPhase == 1 && Board.ScoutSlot == slot && Board.ScoutGeneration == generation
        || Board.FarScoutSlot == slot && Board.FarScoutGeneration == generation; // M5-9b: the far expansion's leg too

    /// <summary>
    /// The known enemy building nearest <paramref name="from"/> (its footprint centre; slot order on ties, seen ones before
    /// ghosts): one the player sees now, or a ghost. False when it knows none. M6-S4: never an ally's.
    /// </summary>
    internal bool NearestEnemyBuilding(Vector2 from, out EntityHandle handle, out int type, out int cell)
    {
        handle = default;
        type = cell = -1;
        float best = float.MaxValue;
        int s = -1;
        while (View.NextBuilding(ref s, out SeenBuilding b))
        {
            if (!View.IsEnemy(b.Owner)) continue;
            float d = Vector2.DistanceSquared(BuildingCentre(b.TypeId, b.Cell), from);
            if (d >= best) continue;
            best = d;
            (handle, type, cell) = (b.Handle, b.TypeId, b.Cell);
        }
        s = -1;
        while (View.NextGhost(ref s, out Vision.BuildingGhost g))
        {
            if (!IsLiveEnemy(g.Owner)) continue;
            float d = Vector2.DistanceSquared(BuildingCentre(g.TypeId, g.Cell), from);
            if (d >= best) continue;
            best = d;
            (handle, type, cell) = (new EntityHandle(s, g.Generation), g.TypeId, g.Cell);
        }
        return type >= 0;
    }

    /// <summary>Whether enemy building <paramref name="building"/> is still known: seen now (<paramref name="seen"/>) or a ghost of that building.</summary>
    internal bool EnemyBuildingKnown(EntityHandle building, out bool seen)
    {
        seen = View.TryGetBuilding(building.Index, out SeenBuilding b) && b.Handle == building && View.IsEnemy(b.Owner);
        return seen || View.TryGetGhost(building.Index, out Vision.BuildingGhost g) && g.Generation == building.Generation && IsLiveEnemy(g.Owner);
    }

    /// <summary>
    /// M5-H5 (BUG-1119): whether <paramref name="owner"/> is an enemy still in the match: an enemy (<see cref="PlayerView.IsEnemy"/>)
    /// not defeated (<see cref="PlayerView.IsDefeated"/>, public under the win rule). The ghosts of a defeated seat's
    /// buildings are fog-correct memory of buildings that collapsed with its defeat (M5-H2); counting them kept a survivor
    /// waiting for a wave it could not afford instead of hunting (Pale Hills seed 2: 18 of a defeated seat's ghosts). So the
    /// AI forgets them: they are no known enemy building, no wave target, and a wave on one turns into a hunt.
    /// </summary>
    internal bool IsLiveEnemy(int owner) => View.IsEnemy(owner) && !View.IsDefeated(owner);

    /// <summary>The centre (m) of the player's Town Hall (as <see cref="BuildOrderExecutor.HallCentre"/> picks it, else its first building); false with no building.</summary>
    internal bool TryHallPoint(out Vector2 point) => TryHallPoint(out point, out _);

    /// <summary>See <see cref="TryHallPoint(out Vector2)"/>; <paramref name="slot"/> is that building's slot (-1 with none).</summary>
    private bool TryHallPoint(out Vector2 point, out int slot)
    {
        int k = -1;
        for (int i = 0; i < OwnBuildingCount && k < 0; i++)
            if (OwnBuildingCells[i] == TownHallCell && OwnBuildingTypes[i] == TownHallType) k = i;
        if (k < 0 && OwnBuildingCount > 0) k = 0;
        point = k < 0 ? default : BuildingCentre(OwnBuildingTypes[k], OwnBuildingCells[k]);
        slot = k < 0 ? -1 : OwnBuildingSlots[k];
        return k >= 0;
    }

    /// <summary>The map's size in meters.</summary>
    internal Vector2 MapSize => new(View.MapWidth * MapConstants.CellSize, View.MapHeight * MapConstants.CellSize);

    /// <summary><paramref name="p"/> clamped half a cell inside the map.</summary>
    internal Vector2 ClampToMap(Vector2 p)
    {
        const float m = MapConstants.CellSize * 0.5f;
        Vector2 size = MapSize;
        return new Vector2(Math.Clamp(p.X, m, size.X - m), Math.Clamp(p.Y, m, size.Y - m));
    }

    // ---------- sending ----------

    /// <summary>The tick a command sent this think applies in.</summary>
    internal int Stamp => Now + 1;

    /// <summary>Sends <paramref name="command"/> through the door; false (and nothing more is sent this think) when the queue is full.</summary>
    internal bool Send(in Command command)
    {
        if (_queueFull) return false;
        if (!_sink.TryEnqueue(command))
        {
            _queueFull = true;
            return false;
        }
        CommandsSent++;
        if (SentForTests != null)
        {
            Command stamped = command;
            stamped.Tick = Stamp;
            SentForTests(stamped);
        }
        return true;
    }

    /// <summary>Whether <paramref name="gold"/> and <paramref name="wood"/> fit what is left this think.</summary>
    internal bool CanAfford(int gold, int wood) => Gold >= gold && Wood >= wood;

    /// <summary>
    /// M5-4g: whether <paramref name="gold"/> and <paramref name="wood"/> fit what is left this think above the reserve
    /// (<see cref="ReserveGold"/> / <see cref="ReserveWood"/>): a kind the cost doesn't use is not checked, so a wood-only
    /// unit may still be paid while the reserve waits on gold.
    /// </summary>
    internal bool CanAffordAboveReserve(int gold, int wood) =>
        (gold == 0 || Gold - gold >= ReserveGold) && (wood == 0 || Wood - wood >= ReserveWood) && CanAfford(gold, wood);

    /// <summary>Takes a sent command's cost off what is left this think.</summary>
    internal void Spend(int gold, int wood)
    {
        Gold -= gold;
        Wood -= wood;
    }

    // ---------- shared orders ----------

    /// <summary>Whether own unit slot <paramref name="slot"/> (generation <paramref name="generation"/>) has an AI command that hasn't applied yet.</summary>
    internal bool OrderedNotApplied(int slot, int generation) =>
        Board.UnitGeneration[slot] == generation && Board.UnitOrderedUntil[slot] >= Now;

    /// <summary>Notes a command to unit slot <paramref name="slot"/> applying at <see cref="Stamp"/> (a Gather: the kind and the node it is for).</summary>
    internal void MarkOrdered(int slot, int generation, byte gatherKind, EntityHandle gatherNode = default)
    {
        Board.UnitGeneration[slot] = generation;
        Board.UnitOrderedUntil[slot] = Stamp;
        Board.GatherKind[slot] = gatherKind;
        Board.GatherNode[slot] = gatherNode;
    }

    /// <summary>
    /// Sends a Build of <paramref name="type"/> anchored at a site found round <paramref name="centreCell"/>, to an idle
    /// worker (the nearest) else the nearest gatherer; fills <paramref name="pending"/> to judge it. False when there is no
    /// site, no worker, not enough left this think, or the queue is full.
    /// </summary>
    internal bool TryBuild(int type, int centreCell, ref PendingOrder pending) => TryBuild(type, centreCell, -1, ref pending);

    /// <summary>
    /// See <see cref="TryBuild(int, int, ref PendingOrder)"/>; M5-4d slice 2: with <paramref name="exactAnchor"/> &gt;= 0, that
    /// anchor first when <see cref="PlayerView.CanPlace"/> allows it and it carries no retry mark (no spacing rule: the old
    /// hall's own spot), else the ring search round <paramref name="centreCell"/>.
    /// </summary>
    internal bool TryBuild(int type, int centreCell, int exactAnchor, ref PendingOrder pending) =>
        TryBuild(type, centreCell, exactAnchor, ref pending, -1, 0);

    /// <summary>
    /// See <see cref="TryBuild(int, int, int, ref PendingOrder)"/>; M5-9b: with <paramref name="builder"/> &gt;= 0, that own
    /// worker (generation <paramref name="builderGeneration"/>, alive and with no AI command pending, whatever it is doing)
    /// is sent rather than <see cref="PickBuilder"/>'s: the far expansion's scout standing by the mine.
    /// </summary>
    internal bool TryBuild(int type, int centreCell, int exactAnchor, ref PendingOrder pending, int builder, int builderGeneration)
    {
        if ((uint)type >= (uint)Data.Buildings.Length || centreCell < 0) return false;
        BuildingDef def = Data.Buildings[type];
        if (!CanAfford(def.CostGold, def.CostWood)) return false;
        // BUG-0791: no worker to send (or the queue full) fails the Build whatever the site, so don't search for one. In the
        // storms fuzz scene every worker was busy and each of 15 due steps found a site at every think (0.9 of a 0.9 ms think).
        // BUG-0941: a rule no cell can pass (a full building store, requires unmet) fails here as in FindSite, before
        // AnyBuilder walks the workers: a blocked step costs one check a think. Same answer, no wait set either way.
        if (!View.CanPlaceAnywhere(type, out _)) return false;
        bool own = builder >= 0 && OwnFreeWorker(builder, builderGeneration);
        if (_queueFull || !own && !AnyBuilder()) return false;
        int searchesBefore = SiteSearches;
        int anchor = exactAnchor >= 0 && !Board.IsBad(type, exactAnchor) && View.CanPlace(type, exactAnchor, out _) ? exactAnchor : FindSite(type, centreCell);
        if (anchor < 0)
        {
            // BUG-0910: only a ring search that ran and found nothing makes the step wait. FindSite's cell-free test (requires
            // unmet, a full building store) cost nothing, and the step must act at the next think once the requirement stands.
            if (SiteSearches != searchesBefore) NoSiteFound = true;
            return false;
        }
        Vector2 at = CellCentre(anchor);
        int generation = builderGeneration, worker = own ? builder : PickBuilder(at, out generation);
        if (worker < 0) return false;
        if (!Send(Command.Build(Player, new EntityHandle(worker, generation), type, at))) return false;
        Spend(def.CostGold, def.CostWood);
        MarkOrdered(worker, generation, 0);
        if (_plannedCount < PlannedScratch)
        {
            _plannedTypes[_plannedCount] = type;
            _plannedCells[_plannedCount++] = anchor;
        }
        pending = new PendingOrder { Kind = PendingKind.Build, AppliesAt = Stamp, TypeId = type, Cell = anchor };
        return true;
    }

    /// <summary>A Build judged: true when an own building of its type stands (or is a site) at its anchor.</summary>
    internal bool BuildAccepted(in PendingOrder p)
    {
        for (int k = 0; k < OwnBuildingCount; k++)
            if (OwnBuildingTypes[k] == p.TypeId && OwnBuildingCells[k] == p.Cell) return true;
        return false;
    }

    /// <summary>
    /// Sends a Train of <paramref name="unitType"/> at the own finished building that trains it with room in its queue and no
    /// command of the AI waiting on it, the shortest queue first (slot order on ties); with <paramref name="emptyQueueOnly"/>
    /// only an empty queue. Fills <paramref name="pending"/> to judge it. False when none can, or not enough is left (M5-4g:
    /// with <paramref name="aboveReserve"/>, not enough above the reserve, <see cref="CanAffordAboveReserve"/>).
    /// </summary>
    internal bool TryTrain(int unitType, bool emptyQueueOnly, ref PendingOrder pending, bool aboveReserve = false)
    {
        if ((uint)unitType >= (uint)Data.Units.Length) return false;
        UnitDef def = Data.Units[unitType];
        if (aboveReserve ? !CanAffordAboveReserve(def.CostGold, def.CostWood) : !CanAfford(def.CostGold, def.CostWood)) return false;
        if (AtUnitLimit(unitType)) return false; // M8-4: with this think's earlier Trains of the type counted
        int best = -1, bestQueue = int.MaxValue;
        for (int k = 0; k < OwnBuildingCount; k++)
        {
            int slot = OwnBuildingSlots[k];
            if (OwnBuildingSites[k] || OwnBuildingTypes[k] != def.TrainedAtTypeId || Board.BuildingBusyUntil[slot] >= Now) continue;
            int queue = View.QueueCount(slot);
            if (emptyQueueOnly && queue > 0 || queue >= bestQueue) continue;
            if (!View.CanTrain(slot, unitType, out _)) continue;
            best = k;
            bestQueue = queue;
        }
        if (best < 0) return false;
        int b = OwnBuildingSlots[best];
        if (!Send(Command.Train(Player, BuildingCentre(OwnBuildingTypes[best], OwnBuildingCells[best]), unitType))) return false;
        Spend(def.CostGold, def.CostWood);
        if (def.MaxAlive > 0)
        {
            // M8-4: counted until it applies (the next tick), so a second Train this think sees it.
            if (_limitSentAt[unitType] != Now) (_limitSentAt[unitType], _limitSent[unitType]) = (Now, 0);
            _limitSent[unitType] += def.SpawnCount;
        }
        Board.BuildingBusyUntil[b] = Stamp;
        View.TryGetBuilding(b, out SeenBuilding seen);
        int ofType = 0, head = -1, n = View.QueueCount(b);
        for (int item = 0; item < n; item++)
        {
            if (!View.TryGetQueueItem(b, item, out int type, out bool isTech)) continue;
            if (item == 0) head = isTech ? -1 : type;
            if (!isTech && type == unitType) ofType++;
        }
        // The head may finish before the judging think only once its remaining ticks have run.
        int popAt = head == unitType ? Now + Math.Max(0, def.TrainTicks - View.QueueProgress(b)) : int.MaxValue;
        pending = new PendingOrder
        {
            Kind = PendingKind.Train, AppliesAt = Stamp, TypeId = unitType, Slot = b, Generation = seen.Handle.Generation,
            QueuedOfType = ofType, HeadMayPopAt = popAt,
        };
        return true;
    }

    /// <summary>
    /// A Train judged: its building still the same own building, and its queue holds one more of the type than when sent,
    /// less one if the head (of the type) may have finished since. The one case it can't tell (refused while that head had
    /// not finished) counts as accepted.
    /// </summary>
    internal bool TrainAccepted(in PendingOrder p)
    {
        if (!View.TryGetBuilding(p.Slot, out SeenBuilding b) || b.Owner != Player || b.Handle.Generation != p.Generation) return false;
        int ofType = 0, n = View.QueueCount(p.Slot);
        for (int item = 0; item < n; item++)
            if (View.TryGetQueueItem(p.Slot, item, out int type, out bool isTech) && !isTech && type == p.TypeId) ofType++;
        int mayHavePopped = Now >= p.HeadMayPopAt ? 1 : 0;
        return ofType >= p.QueuedOfType + 1 - mayHavePopped;
    }

    /// <summary>Whether tech <paramref name="tech"/> is researched or in one of the player's queues.</summary>
    internal bool TechResearchedOrQueued(int tech)
    {
        if (View.HasTech(tech)) return true;
        for (int k = 0; k < OwnBuildingCount; k++)
        {
            int slot = OwnBuildingSlots[k], n = View.QueueCount(slot);
            for (int item = 0; item < n; item++)
                if (View.TryGetQueueItem(slot, item, out int type, out bool isTech) && isTech && type == tech) return true;
        }
        return false;
    }

    /// <summary>Sends a Research of <paramref name="tech"/> at the first own finished building that may research it now; false when none may or not enough is left.</summary>
    internal bool TryResearch(int tech, ref PendingOrder pending)
    {
        if ((uint)tech >= (uint)Data.Techs.Length) return false;
        TechDef def = Data.Techs[tech];
        if (!CanAfford(def.CostGold, def.CostWood)) return false;
        for (int k = 0; k < OwnBuildingCount; k++)
        {
            int slot = OwnBuildingSlots[k];
            if (OwnBuildingSites[k] || Board.BuildingBusyUntil[slot] >= Now || !View.CanResearch(slot, tech, out _)) continue;
            if (!Send(Command.Research(Player, BuildingCentre(OwnBuildingTypes[k], OwnBuildingCells[k]), tech))) return false;
            Spend(def.CostGold, def.CostWood);
            Board.BuildingBusyUntil[slot] = Stamp;
            pending = new PendingOrder { Kind = PendingKind.Research, AppliesAt = Stamp, TypeId = tech };
            return true;
        }
        return false;
    }

    // ---------- placement ----------

    /// <summary>
    /// A site for a building of <paramref name="type"/>: the first anchor, ring by ring outward from
    /// <paramref name="centreCell"/> (Chebyshev rings up to <see cref="AiRulesDef.PlacementSearchCells"/>, each walked in a
    /// fixed order), whose footprint, centred on the ring cell, carries no retry mark, keeps <see cref="AiRulesDef.SpacingCells"/>
    /// free round the player's buildings (and this think's sites) and the gold mines it knows nearby, and passes <see cref="PlayerView.CanPlace"/>;
    /// -1 for none.
    /// </summary>
    internal int FindSite(int type, int centreCell)
    {
        // A rule no cell can pass (cost, a full building store, the type's requires) fails every candidate: don't search (BUG-0572).
        if (!View.CanPlaceAnywhere(type, out _)) return -1;
        SiteSearches++;
        BuildingDef def = Data.Buildings[type];
        int w = View.MapWidth, h = View.MapHeight, fw = def.FootprintWidth, fh = def.FootprintHeight;
        int cx = centreCell % w, cy = centreCell / w, radius = Rules.PlacementSearchCells;
        CollectMines(cx, cy, radius + Rules.SpacingCells + DataLimits.MaxFootprint);
        for (int r = 0; r <= radius; r++)
        {
            int ring = r == 0 ? 1 : 8 * r;
            for (int i = 0; i < ring; i++)
            {
                RingCell(cx, cy, r, i, out int x, out int y);
                int ax = x - fw / 2, ay = y - fh / 2;
                if (ax < 0 || ay < 0 || ax + fw > w || ay + fh > h) continue;
                int anchor = ay * w + ax;
                if (Board.IsBad(type, anchor) || !Spaced(ax, ay, fw, fh)) continue;
                if (View.CanPlace(type, anchor, out _)) return anchor;
            }
        }
        return -1;
    }

    /// <summary>Cell <paramref name="i"/> of the Chebyshev ring of radius <paramref name="r"/> round (cx, cy): the top row left to right, the right column down, the bottom row right to left, the left column up.</summary>
    private static void RingCell(int cx, int cy, int r, int i, out int x, out int y)
    {
        if (r == 0)
        {
            x = cx;
            y = cy;
            return;
        }
        int side = 2 * r;
        if (i < side) { x = cx - r + i; y = cy - r; return; }
        i -= side;
        if (i < side) { x = cx + r; y = cy - r + i; return; }
        i -= side;
        if (i < side) { x = cx + r - i; y = cy + r; return; }
        i -= side;
        x = cx - r;
        y = cy + r - i;
    }

    // The sites this think's Builds took (they stand in the world only once the Builds apply): the spacing rule keeps clear of them.
    private const int PlannedScratch = 16;
    private readonly int[] _plannedTypes = new int[PlannedScratch];
    private readonly int[] _plannedCells = new int[PlannedScratch];
    private int _plannedCount;

    private const int MineScratch = 16;
    private readonly int[] _mineCells = new int[MineScratch];
    private readonly int[] _mineTypes = new int[MineScratch];
    private int _mineCount;

    /// <summary>The known gold mines within <paramref name="reach"/> cells of (cx, cy), at most <see cref="MineScratch"/>, for the spacing rule.</summary>
    private void CollectMines(int cx, int cy, int reach)
    {
        _mineCount = 0;
        int w = View.MapWidth, s = -1;
        while (_mineCount < MineScratch && View.NextResource(ref s, out SeenResource node))
        {
            if (Data.Resources[node.TypeId].Resource != ResourceKind.Gold) continue;
            int dx = node.Cell % w - cx, dy = node.Cell / w - cy;
            if (Math.Abs(dx) > reach || Math.Abs(dy) > reach) continue;
            _mineCells[_mineCount] = node.Cell;
            _mineTypes[_mineCount] = node.TypeId;
            _mineCount++;
        }
    }

    /// <summary>Whether a footprint at (ax, ay) keeps the spacing ring free of the player's buildings, the sites this think's Builds took, and the nearby mines.</summary>
    private bool Spaced(int ax, int ay, int fw, int fh)
    {
        int s = Rules.SpacingCells, w = View.MapWidth;
        int x0 = ax - s, y0 = ay - s, bw = fw + 2 * s, bh = fh + 2 * s;
        for (int k = 0; k < OwnBuildingCount; k++)
        {
            BuildingDef d = Data.Buildings[OwnBuildingTypes[k]];
            if (Overlaps(OwnBuildingCells[k], d.FootprintWidth, d.FootprintHeight, x0, y0, bw, bh, w)) return false;
        }
        for (int k = 0; k < _plannedCount; k++)
        {
            BuildingDef d = Data.Buildings[_plannedTypes[k]];
            if (Overlaps(_plannedCells[k], d.FootprintWidth, d.FootprintHeight, x0, y0, bw, bh, w)) return false;
        }
        for (int k = 0; k < _mineCount; k++)
        {
            ResourceDef d = Data.Resources[_mineTypes[k]];
            if (Overlaps(_mineCells[k], d.FootprintWidth, d.FootprintHeight, x0, y0, bw, bh, w)) return false;
        }
        return true;
    }

    private static bool Overlaps(int cell, int aw, int ah, int x0, int y0, int bw, int bh, int width)
    {
        int ax = cell % width, ay = cell / width;
        return ax < x0 + bw && x0 < ax + aw && ay < y0 + bh && y0 < ay + ah;
    }

    /// <summary>
    /// The worker to send to build at <paramref name="at"/>: the nearest idle one, else the nearest gathering or returning one,
    /// never one with a command not yet applied, the scout nor one fleeing (M5-4b); -1 for none. M6-S12: with
    /// <paramref name="idleOnly"/> an idle one only (the blind re-scout, <see cref="ScoutManager.Rescout"/>).
    /// </summary>
    internal int PickBuilder(Vector2 at, out int generation, bool idleOnly = false)
    {
        int best = -1, bestRank = int.MaxValue;
        float bestDistance = float.MaxValue;
        generation = 0;
        for (int k = 0; k < WorkerCount; k++)
        {
            int slot = WorkerSlots[k];
            int rank = BuilderRank(slot, out SeenUnit u);
            if (rank == 2 || idleOnly && rank != 0) continue;
            float d = Vector2.DistanceSquared(u.Position, at);
            if (rank > bestRank || rank == bestRank && d >= bestDistance) continue;
            best = slot;
            bestRank = rank;
            bestDistance = d;
            generation = u.Handle.Generation;
        }
        return best;
    }

    /// <summary>
    /// M6-S14 (BUG-1554 / 1556): the worker a blind seat with no idle one sends on its re-scout: of the workers the economy
    /// set gathering <paramref name="kind"/> (<see cref="EconomyManager.Gold"/> or <see cref="EconomyManager.Wood"/>, the kind
    /// the seat knows a node of: <see cref="Blackboard.GatherKind"/> for this unit) and on the loop now (walking, at the node or
    /// waiting with a load: a gatherer spends most of its time walking, so <see cref="PickBuilder"/>'s gathering-or-returning
    /// rank alone would rarely find one on a window's think), with no AI command pending, not the scout nor fleeing, the one
    /// nearest <paramref name="at"/> (slot order on ties); -1 for none. Allocates nothing.
    /// </summary>
    internal int PickGatherer(Vector2 at, byte kind, out int generation)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        generation = 0;
        for (int k = 0; k < WorkerCount; k++)
        {
            int slot = WorkerSlots[k];
            if (!View.TryGetUnit(slot, out SeenUnit u) || u.State is not (UnitState.Moving or UnitState.Gathering or UnitState.Returning)
                || Board.UnitGeneration[slot] != u.Handle.Generation || (Board.GatherKind[slot] & (EconomyManager.Gold | EconomyManager.Wood)) != kind
                || OrderedNotApplied(slot, u.Handle.Generation) || IsScout(slot, u.Handle.Generation) || IsFleeing(slot, u.Handle.Generation)) continue;
            float d = Vector2.DistanceSquared(u.Position, at);
            if (d >= bestDistance) continue;
            best = slot;
            bestDistance = d;
            generation = u.Handle.Generation;
        }
        return best;
    }

    /// <summary>M5-9b: whether unit slot <paramref name="slot"/> holds the player's live worker of <paramref name="generation"/> with no AI command pending.</summary>
    private bool OwnFreeWorker(int slot, int generation) =>
        OwnUnit(slot, generation, out SeenUnit u) && IsWorkerType[u.TypeId] && !OrderedNotApplied(slot, generation);

    /// <summary>
    /// M5-9b: own unit slot <paramref name="slot"/>'s unit, if it is the player's own of <paramref name="generation"/> (the far
    /// expansion's leg worker): a same-player test, as the scout's (with shared vision the view answers an ally's units too).
    /// </summary>
    internal bool OwnUnit(int slot, int generation, out SeenUnit u) =>
        View.TryGetUnit(slot, out u) && u.Owner == Player && u.Handle.Generation == generation;

    /// <summary>Whether <see cref="PickBuilder"/> would find a worker anywhere (BUG-0791: checked before a site search).</summary>
    internal bool AnyBuilder()
    {
        for (int k = 0; k < WorkerCount; k++)
            if (BuilderRank(WorkerSlots[k], out _) < 2) return true;
        return false;
    }

    /// <summary>Worker slot <paramref name="slot"/> as a builder: 0 idle, 1 gathering or returning, 2 not one (unseen, ordered, the scout, fleeing, busy).</summary>
    private int BuilderRank(int slot, out SeenUnit u)
    {
        if (!View.TryGetUnit(slot, out u) || OrderedNotApplied(slot, u.Handle.Generation) || IsScout(slot, u.Handle.Generation)
            || IsFleeing(slot, u.Handle.Generation)) return 2;
        return u.State == UnitState.Idle ? 0 : u.State is UnitState.Gathering or UnitState.Returning ? 1 : 2;
    }

    // ---------- geometry and data ----------

    /// <summary>The centre (m) of cell <paramref name="cell"/>.</summary>
    internal Vector2 CellCentre(int cell)
    {
        int w = View.MapWidth;
        return new Vector2((cell % w + 0.5f) * MapConstants.CellSize, (cell / w + 0.5f) * MapConstants.CellSize);
    }

    /// <summary>The centre (m) of a footprint of building type <paramref name="type"/> anchored at <paramref name="anchor"/>.</summary>
    internal Vector2 BuildingCentre(int type, int anchor)
    {
        BuildingDef d = Data.Buildings[type];
        int w = View.MapWidth;
        return new Vector2((anchor % w + d.FootprintWidth * 0.5f) * MapConstants.CellSize, (anchor / w + d.FootprintHeight * 0.5f) * MapConstants.CellSize);
    }

    /// <summary>The centre (m) of a resource footprint of type <paramref name="type"/> anchored at <paramref name="anchor"/>.</summary>
    internal Vector2 NodeCentre(int type, int anchor)
    {
        ResourceDef d = Data.Resources[type];
        int w = View.MapWidth;
        return new Vector2((anchor % w + d.FootprintWidth * 0.5f) * MapConstants.CellSize, (anchor / w + d.FootprintHeight * 0.5f) * MapConstants.CellSize);
    }

    /// <summary>The cell a <paramref name="width"/> x <paramref name="height"/> footprint anchored at <paramref name="anchor"/> is centred on (what <see cref="FindSite"/> searches round).</summary>
    internal int CentreCellOf(int width, int height, int anchor)
    {
        int w = View.MapWidth;
        return (anchor / w + height / 2) * w + anchor % w + width / 2;
    }

    /// <summary>The faction's building of <paramref name="slot"/>, or -1.</summary>
    private int OfSlot(BuildingSlot slot)
    {
        foreach (BuildingDef b in Data.Buildings)
            if (b.Faction == Faction && b.Slot == slot) return b.Id;
        return -1;
    }
}
