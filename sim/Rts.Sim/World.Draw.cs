using Rts.Sim.Economy;
using Rts.Sim.Save;

namespace Rts.Sim;

// M6-S13: the owner's draw rule (docs/02 "Game flow" 4, docs/03 "Implementation (M6-S13)", docs/01 2026-11-25-1437). A match
// is spent on a tick when it is not over, at least two sides that ever built still stand, and no undefeated seat can still
// train a unit (M6-SH3 made "can still train" exact: CanStillTrain). The clock counts the spent ticks in a row; a tick that is not spent, on which a non-summoned unit died or on
// which a seat was defeated sets it back to 0. When it reaches rules.json's draw.afterSeconds the match is drawn: over for
// good, nobody defeated. Data without the draw block has no rule: the clock stays 0.
public sealed partial class World
{
    // The ticks the match has been spent without a break (0 to DrawWaitTicks; DrawWaitTicks exactly when drawn). Hashed and
    // saved only when not 0 (with _drawn), so a match that is never spent hashes and saves as before the rule.
    private int _drawClock;
    private bool _drawn;
    // M6-S18 (Request 60): bit p set when seat p stood on the tick the match was drawn (had built, not defeated); 0 while not
    // drawn. Saved with the DRAW part, not hashed: it changes no rule (docs/01 2026-11-30 (b) (2)). SaveFormat.MaxPlayers is 16.
    private int _stoodAtDraw;
    // M6-SH3: per seat, the unit types "can still train" looks at (its faction's; every type for a seat with no faction, test
    // data) and whether one of them costs nothing (gold and wood 0: the seat always can). Derived from the data and the seats.
    private int[][] _drawUnits = System.Array.Empty<int[]>();
    private bool[] _drawFree = System.Array.Empty<bool>();
    // M6-S15 (BUG-1893): per seat, the drop-off building types the clause looks at (its faction's; every drop-off type for a
    // seat with no faction, test data). Derived from the data and the seats, as _drawUnits is.
    private int[][] _drawDropOffs = System.Array.Empty<int[]>();

    /// <summary>M6-S13: the wait in ticks the match must stay spent before it is drawn (<c>rules.json</c> <c>draw.afterSeconds</c>); 0 = the data has no draw rule.</summary>
    public int DrawWaitTicks => Data.Rules.DrawAfterTicks;

    /// <summary>
    /// M6-S13: true once the match ended in a draw (it stayed spent for <see cref="DrawWaitTicks"/>): <see cref="MatchOver"/> is
    /// true with it, nobody was defeated by it, and both stay true for good. Hashed and saved.
    /// </summary>
    public bool MatchDrawn => _drawn;

    /// <summary>
    /// M6-S18 (Request 60, BUG-1790): whether seat <paramref name="player"/> stood on the tick the match was drawn: it had
    /// built and was not defeated then. False for every seat while the match is not drawn, for a seat that first builds after
    /// the draw, and for a player outside the match; a seat that stood keeps reading true after it falls. No seat can fall on
    /// the draw tick itself (a defeat on a tick sets the draw clock back to 0, so that tick is never the draw's). Saved, not
    /// hashed; the same live, after a load and in playback.
    /// </summary>
    public bool StoodAtDraw(int player) => (uint)player < (uint)_ledger.Defeated.Length && (_stoodAtDraw & (1 << player)) != 0;

    /// <summary>M6-S13: the ticks the match has been spent in a row (0 when it is not, or with no draw rule; <see cref="DrawWaitTicks"/> once drawn).</summary>
    public int DrawClock => _drawClock;

    /// <summary>
    /// M6-S13, for the view's countdown: the ticks left before the draw while the clock runs (1 to <see cref="DrawWaitTicks"/>
    /// - 1 after the first spent tick); -1 when it is not running (no draw rule, the match is not spent, or it is over).
    /// </summary>
    public int DrawTicksLeft => _drawClock == 0 || _drawn || _matchOverLatched ? -1 : DrawWaitTicks - _drawClock;

    /// <summary>Whether the draw state is away from its start (a clock running or a draw): the state hash and the save carry it only then.</summary>
    internal bool DrawStateSet => _drawClock != 0 || _drawn;

    /// <summary>Fills the per-seat unit lists and free flags from the data and the seats (derived: in every save and replay header).</summary>
    private void InitDraw(SimConfig config)
    {
        _drawUnits = new int[config.PlayerCount][];
        _drawFree = new bool[config.PlayerCount];
        _drawDropOffs = new int[config.PlayerCount][];
        for (int p = 0; p < config.PlayerCount; p++)
        {
            int faction = FactionOf(p);
            int dropOffs = 0;
            foreach (Data.BuildingDef b in Data.Buildings)
                if (b.DropOff && (faction < 0 || b.Faction == faction)) dropOffs++;
            _drawDropOffs[p] = new int[dropOffs];
            dropOffs = 0;
            foreach (Data.BuildingDef b in Data.Buildings)
                if (b.DropOff && (faction < 0 || b.Faction == faction)) _drawDropOffs[p][dropOffs++] = b.Id;
            // M8-6 (Request 56 G6): a summoned-slot type is never trained (no cost, no producer), so it is no unit the seat
            // "can still train": left out, or its zero cost would make every seat of its faction always able to.
            int trainable = 0;
            for (int t = 0; t < Data.Units.Length; t++)
                if ((faction < 0 || Data.Units[t].Faction == faction) && !Data.Units[t].IsSummonedSlot) trainable++;
            int[] units = new int[trainable];
            trainable = 0;
            // Faction ids in id order, as the faction's list holds them; test data without factions: every type is the seat's.
            for (int t = 0; t < Data.Units.Length; t++)
                if ((faction < 0 || Data.Units[t].Faction == faction) && !Data.Units[t].IsSummonedSlot) units[trainable++] = t;
            _drawUnits[p] = units;
            foreach (int t in units)
                if (Data.Units[t].CostGold == 0 && Data.Units[t].CostWood == 0) _drawFree[p] = true;
        }
    }

    /// <summary>
    /// M6-SH3 (docs/02 "Game flow" 4, docs/03 "Implementation (M6-SH3)" B, docs/01 2026-11-27 second row): whether
    /// <paramref name="player"/> can still train a unit. (a) A unit item of its is being trained, or one waits in a queue with
    /// population room for it now; or (b) it can produce (a finished unit-producing building or a live worker) and, for at least
    /// one unit type of its faction not at its <c>maxAlive</c> limit, its gold reach is at least the type's gold cost and its
    /// wood reach at least its wood cost. A resource's reach is the bank, plus, only with a live worker and a finished drop-off
    /// of its own, what its units carry and what is left on the map. M6-S15 (BUG-1893, docs/01 2026-11-27-1857 (2)): a seat
    /// with a live worker and no finished drop-off also counts the carried and map resources when, for one drop-off type of
    /// its faction, the bank pays that building and the bank less its price, plus the carried and map resources, pays a unit
    /// type not at its limit (the drop-off's requirements are not asked). Population room is not asked in (b). A faction with a
    /// unit that costs nothing always can. Reads counters only; allocates nothing.
    /// </summary>
    public bool CanStillTrain(int player)
    {
        if (!_ledger.Has(player)) return false;
        if (_drawFree[player] || _ledger.TrainingUnits[player] > 0) return true;
        Data.GameData data = Data;
        // (a) a waiting item with room now: any waiting unit type whose item fits under the cap.
        if (_ledger.QueuedUnits[player] > _ledger.TrainingUnits[player])
        {
            int room = _ledger.HalfPopCap[player] - _ledger.HalfPop[player];
            for (int t = 0; t < data.Units.Length; t++)
                if (_ledger.WaitingUnits(player, t) > 0 && data.Units[t].ItemHalfPop <= room) return true;
        }
        // (b) can produce and can pay for a type not at its limit.
        bool worker = _ledger.LiveWorkers[player] > 0;
        if (!worker && _ledger.ProductionBuildings[player] == 0) return false;
        long gold = _ledger.Gold[player], wood = _ledger.Wood[player];
        if (worker && _ledger.FinishedDropOffs[player] > 0)
            return PaysForAUnit(player, gold + _ledger.CarriedGold[player] + Resources.GoldLeft, wood + _ledger.CarriedWood[player] + Resources.WoodLeft);
        if (PaysForAUnit(player, gold, wood)) return true;
        if (!worker) return false;
        // M6-S15 (BUG-1893): no finished drop-off, a worker: a drop-off the bank pays for, then a unit from what is left.
        int[] dropOffs = _drawDropOffs[player];
        for (int k = 0; k < dropOffs.Length; k++)
        {
            Data.BuildingDef def = data.Buildings[dropOffs[k]];
            if (gold < def.CostGold || wood < def.CostWood) continue;
            if (PaysForAUnit(player, gold - def.CostGold + _ledger.CarriedGold[player] + Resources.GoldLeft,
                    wood - def.CostWood + _ledger.CarriedWood[player] + Resources.WoodLeft)) return true;
        }
        return false;
    }

    /// <summary>Whether <paramref name="gold"/> and <paramref name="wood"/> pay for one of <paramref name="player"/>'s unit types not at its <c>maxAlive</c>.</summary>
    private bool PaysForAUnit(int player, long gold, long wood)
    {
        int[] units = _drawUnits[player];
        for (int k = 0; k < units.Length; k++)
        {
            Data.UnitDef def = Data.Units[units[k]];
            if (gold < def.CostGold || wood < def.CostWood) continue;
            if (def.MaxAlive > 0 && _ledger.LimitedCount(player, units[k]) + def.SpawnCount > def.MaxAlive) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// M6-S13: whether the match is spent now: not over, at least two sides that ever built still stand, and no undefeated
    /// seat <see cref="CanStillTrain"/>. Seats walked in player order.
    /// </summary>
    public bool MatchSpent => !MatchOver && TwoSidesStand() && !AnySeatCanTrain();

    private bool TwoSidesStand()
    {
        int first = -1;
        for (int p = 0; p < _ledger.EverBuilt.Length; p++)
        {
            if (!_ledger.EverBuilt[p] || _ledger.Defeated[p]) continue;
            if (first < 0) first = p;
            else if (!AreAllied(first, p)) return true;
        }
        return false;
    }

    private bool AnySeatCanTrain()
    {
        for (int p = 0; p < _ledger.Defeated.Length; p++)
            if (!_ledger.Defeated[p] && CanStillTrain(p)) return true;
        return false;
    }

    /// <summary>
    /// Phase 11c (M6-S13), right after the defeat check (a win on this tick stands: a match with a result is not spent): the
    /// clock goes up on a spent tick, back to 0 on a tick that is not spent, on which a non-summoned unit died or a seat was
    /// defeated; at the wait the match is drawn (the result latched, no seat defeated, nothing freed, no event). Nothing to do
    /// without a draw rule or once drawn.
    /// </summary>
    internal void UpdateDraw()
    {
        // The units freed since the last check (this tick's deaths: phases 1-11; a summon's death or expiry is not counted),
        // zeroed every tick so the count is 0 between ticks whether or not the rule runs.
        bool died = Units.PermanentFrees != 0;
        Units.PermanentFrees = 0;
        if (DrawWaitTicks == 0 || _drawn) return;
        if (died || DefeatEventCount > 0 || !MatchSpent)
        {
            _drawClock = 0;
            return;
        }
        if (++_drawClock < DrawWaitTicks) return;
        _drawn = true;
        _matchOverLatched = true;
        // M6-S18 (Request 60): the seats that stand at the draw, kept for good (a seat that falls later still stood).
        int stood = 0;
        for (int p = 0; p < _ledger.Defeated.Length; p++)
            if (_ledger.EverBuilt[p] && !_ledger.Defeated[p]) stood |= 1 << p;
        _stoodAtDraw = stood;
    }

    /// <summary>Test seam (M6-S18, criterion 7): sets the stood-at-draw seats directly, to show the state hash does not read them.</summary>
    internal void SetStoodAtDrawForTests(int mask) => _stoodAtDraw = mask;

    /// <summary>Rebuilds every count the draw check reads from the stores (a load; a test that wrote store arrays directly).</summary>
    internal void RecountDraw() => _ledger.RecountDraw(Units, Buildings);

    /// <summary>The draw part (<c>DRAW</c>, inside <c>WRLD</c>): written exactly when the data has a draw rule and the state is set, so a world whose clock is 0 and that is not drawn saves exactly as before the rule.</summary>
    private void WriteDraw(SaveWriter w)
    {
        if (DrawWaitTicks == 0 || !DrawStateSet) return;
        w.Tag(SaveFormat.TagDraw);
        w.Write(_drawClock);
        w.Write(_drawn);
        if (_drawn) w.Write(_stoodAtDraw); // M6-S18 (format 12): the seats that stood at the draw, a bit per seat
    }

    /// <summary>
    /// Reads what <see cref="WriteDraw"/> wrote, after the result flag. A part on data without a draw rule, one that holds
    /// nothing (clock 0, not drawn), a clock below 0 or above the wait, a clock at the wait without the draw, a draw whose
    /// clock is not the wait, a draw without the result flag or (M6-SH3, BUG-1730) a running clock with the result flag is
    /// refused, never trusted.
    /// </summary>
    private void ReadDraw(SaveReader r)
    {
        _drawClock = 0;
        _drawn = false;
        _stoodAtDraw = 0;
        if (!r.TryTag(SaveFormat.TagDraw)) return;
        int wait = DrawWaitTicks;
        int clock = r.ReadInt32();
        bool drawn = r.ReadBool();
        // M6-S18 (format 12): a drawn match's seats that stood: a bit at or beyond the player count, or none, is refused
        // (CheckStoodAtDraw checks each against the ledger once it is read).
        int stood = drawn ? r.ReadInt32() : 0;
        if (!r.Check(!drawn || (stood != 0 && (stood & ~((1 << _ledger.Defeated.Length) - 1)) == 0))) return;
        if (!r.Check(wait > 0 && clock >= 0 && clock <= wait && (clock != 0 || drawn))) return;
        // M6-SH3 (BUG-1730): a running clock on a match already won (the result latched, not drawn) is refused too: the sim
        // never writes it (a won tick is not spent, so the clock is 0 between ticks).
        if (!r.Check(drawn ? clock == wait && _matchOverLatched : clock < wait && !_matchOverLatched)) return;
        _drawClock = clock;
        _drawn = drawn;
        _stoodAtDraw = stood;
    }

    /// <summary>
    /// M6-S18: after the ledger is read, every seat that stood at the draw had built (a seat that never built never stands),
    /// and the seats that stood are at least two sides (the draw needs two standing sides). A forged part is refused.
    /// </summary>
    private bool CheckStoodAtDraw(SaveReader r)
    {
        if (r.Failed || !_drawn) return !r.Failed;
        int first = -1;
        bool twoSides = false;
        for (int p = 0; p < _ledger.Defeated.Length; p++)
        {
            if ((_stoodAtDraw & (1 << p)) == 0) continue;
            if (!r.Check(_ledger.EverBuilt[p])) return false;
            if (first < 0) first = p;
            else if (!AreAllied(first, p)) twoSides = true;
        }
        return r.Check(twoSides);
    }
}
