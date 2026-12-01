using Rts.Sim.Commands;
using Rts.Sim.Orders;
using Rts.Sim.Save;

namespace Rts.Sim.Entities;

// M6-S2: the unit store in a save, every array whole (docs/03 "Save/load and replays"): the hashed fields, the ones outside
// the hash that decide later ticks (Flank, the counted population and live flags, the free list) and the render ones
// (PrevPosition, PrevFacing), plus the statuses. M6-S18 (format 12): then the riders' part (RIDR): the queued-gather bit and
// the last swing's end of every slot. M7-1 (format 10): then the regeneration part (REGN): the last damage tick and the
// accumulator of every slot, and the statuses' derived regenerating counts.
public sealed partial class UnitStore
{
    /// <summary>Writes every slot's every field, the free list and the derived counters (M6-S2).</summary>
    internal void WriteTo(SaveWriter w)
    {
        w.Tag(SaveFormat.TagUnits);
        w.Write(Capacity);
        w.WriteArray(Position);
        w.WriteArray(PrevPosition);
        w.WriteArray(Velocity);
        w.WriteArray(Facing);
        w.WriteArray(PrevFacing);
        w.WriteArray(Owner);
        w.WriteArray(TypeId);
        w.WriteArray(Speed);
        w.WriteArray(Radius);
        w.WriteArray(State);
        w.WriteArray(Goal);
        w.WriteArray(GoalCell);
        w.WriteArray(OrderTick);
        w.WriteArray(StuckTicks);
        w.WriteArray(BestRemaining);
        w.WriteArray(WalkBack);
        w.WriteArray(Flank);
        w.WriteArray(Hold);
        w.WriteArray(QueueCount);
        w.WriteArray(QueueKind);
        w.WriteArray(QueuePosition);
        w.WriteArray(QueueTypeId);
        w.WriteArray(BuildTarget);
        w.WriteArray(GatherNode);
        w.WriteArray(GatherSite);
        w.WriteArray(GatherProgress);
        w.WriteArray(Cargo);
        w.WriteArray(CargoKind);
        w.WriteArray(Hp);
        w.WriteArray(Target);
        w.WriteArray(TargetIsBuilding);
        w.WriteArray(CooldownTicks);
        w.WriteArray(WindupTicks);
        w.WriteArray(LastAttacker);
        w.WriteArray(AnchorPosition);
        w.WriteArray(Mode);
        w.WriteArray(ChaseBest);
        w.WriteArray(ChaseStall);
        w.WriteArray(Ignored);
        w.WriteArray(IgnoredIsBuilding);
        w.WriteArray(ChasePrev);
        w.WriteArray(ChasePrevIsBuilding);
        w.WriteArray(ChaseSwitches);
        w.WriteArray(ChaseChainBest);
        w.WriteArray(GiveUps);
        w.WriteArray(Repick);
        w.WriteArray(CastAbility);
        w.WriteArray(CastTicks);
        w.WriteArray(CastPoint);
        w.WriteArray(AbilityReadyTick);
        w.WriteArray(ExpiresAtTick);
        w.WriteArray(Alive);
        w.WriteArray(Generation);
        w.WriteArray(_belowHp);
        w.WriteArray(_freeList);
        w.WriteArray(_countedHalfPop);
        w.WriteArray(_countedLive);
        w.Write(_freeCount);
        w.Write(CasterCount);
        w.Write(BelowHpUnits);
        w.Write(SummonedUnits);
        Statuses.WriteTo(w);
        // M6-S18 (format 12): the riders' part, between the statuses and REGN: the queued-gather bit (BUG-1490, hashed) and the
        // last swing's end (Request 61, not hashed), a byte per slot each; written exactly when a slot holds either ("zero is
        // free", as DRAW, FRST and STIL), so a save with neither is format 11's bytes but for the version.
        if (HasRiders())
        {
            w.Tag(SaveFormat.TagRiders);
            w.WriteArray(QueuedGather);
            w.WriteArray(LastSwing);
        }
        // M7-1 (format 10): regeneration, its own tagged part at the end of the store, after the statuses.
        w.Tag(SaveFormat.TagRegen);
        w.WriteArray(LastDamagedTick);
        w.WriteArray(RegenAccum);
        Statuses.WriteRegenTo(w);
        // M8-1 (format 10 still): the forest stealth's part, written exactly when the data has a faction with the bonus (the
        // arrays exist then), so a save on other data is the bytes it was.
        Forest?.WriteTo(w);
        // M8-2 (format 10 still): the stand-still stealth's part, written exactly when the data has a unit type with the field.
        Still?.WriteTo(w);
    }

    /// <summary>M6-S18: whether any slot holds a queued-gather bit or a swing's end (the riders' part is written exactly then).</summary>
    private bool HasRiders()
    {
        for (int i = 0; i < Capacity; i++)
            if (QueuedGather[i] || LastSwing[i] != Combat.SwingEnd.None) return true;
        return false;
    }

    /// <summary>
    /// Reads what <see cref="WriteTo"/> wrote into this store of the same capacity (M6-S2). Checks the structure the next
    /// tick indexes by: the free count, every live slot's owner below <paramref name="players"/> and type below
    /// <paramref name="unitTypes"/>, the free list's slots, the queue counts, the enum values and every status id (below
    /// <paramref name="statuses"/>' length). BUG-1165: the regeneration part against the entries and the save's
    /// <paramref name="tick"/> (a live unit's last damage tick is -1 or at most <paramref name="tick"/>; a free slot's is -1
    /// with an empty accumulator; the regenerating counts equal the entries). BUG-1220: a free slot holds no status entry,
    /// and the stealth / blind counts and their totals equal the entries (<see cref="StatusStore.ReadFrom"/>).
    /// </summary>
    internal void ReadFrom(SaveReader r, int players, int unitTypes, System.Collections.Immutable.ImmutableArray<Data.StatusDef> statuses, int tick)
    {
        if (!r.Expect(SaveFormat.TagUnits) || !r.Check(r.ReadInt32() == Capacity)) return;
        r.ReadArray(Position);
        r.ReadArray(PrevPosition);
        r.ReadArray(Velocity);
        r.ReadArray(Facing);
        r.ReadArray(PrevFacing);
        r.ReadArray(Owner);
        r.ReadArray(TypeId);
        r.ReadArray(Speed);
        r.ReadArray(Radius);
        r.ReadByteEnums(State, (byte)UnitState.Casting);
        r.ReadArray(Goal);
        r.ReadArray(GoalCell);
        r.ReadArray(OrderTick);
        r.ReadArray(StuckTicks);
        r.ReadArray(BestRemaining);
        r.ReadArray(WalkBack);
        r.ReadArray(Flank);
        r.ReadBools(Hold);
        r.ReadArray(QueueCount);
        r.ReadIntEnums(QueueKind, (int)CommandKind.UseAbility);
        r.ReadArray(QueuePosition);
        r.ReadArray(QueueTypeId);
        r.ReadArray(BuildTarget);
        r.ReadArray(GatherNode);
        r.ReadArray(GatherSite);
        r.ReadArray(GatherProgress);
        r.ReadArray(Cargo);
        r.ReadIntEnums(CargoKind, (int)Data.ResourceKind.Wood);
        r.ReadArray(Hp);
        r.ReadArray(Target);
        r.ReadBools(TargetIsBuilding);
        r.ReadArray(CooldownTicks);
        r.ReadArray(WindupTicks);
        r.ReadArray(LastAttacker);
        r.ReadArray(AnchorPosition);
        r.ReadByteEnums(Mode, (byte)Combat.CombatMode.Ordered);
        r.ReadArray(ChaseBest);
        r.ReadArray(ChaseStall);
        r.ReadArray(Ignored);
        r.ReadBools(IgnoredIsBuilding);
        r.ReadArray(ChasePrev);
        r.ReadBools(ChasePrevIsBuilding);
        r.ReadArray(ChaseSwitches);
        r.ReadArray(ChaseChainBest);
        r.ReadArray(GiveUps);
        r.ReadBools(Repick);
        r.ReadArray(CastAbility);
        r.ReadArray(CastTicks);
        r.ReadArray(CastPoint);
        r.ReadArray(AbilityReadyTick);
        r.ReadArray(ExpiresAtTick);
        r.ReadBools(Alive);
        r.ReadArray(Generation);
        r.ReadBools(_belowHp);
        r.ReadArray(_freeList);
        r.ReadArray(_countedHalfPop);
        r.ReadBools(_countedLive);
        _freeCount = r.ReadInt32In(0, Capacity);
        CasterCount = r.ReadInt32In(0, Capacity);
        BelowHpUnits = r.ReadInt32In(0, Capacity);
        SummonedUnits = r.ReadInt32In(0, Capacity);
        Statuses.ReadFrom(r, statuses);
        // M6-S18 (format 12): the riders' part when the next word is its tag; a swing's end outside the enum is refused here, a
        // part that holds nothing (never written) and a queued-gather bit on a unit not on a gather loop with an order behind
        // it below.
        if (r.Failed) return;
        if (r.TryTag(SaveFormat.TagRiders))
        {
            r.ReadBools(QueuedGather);
            r.ReadByteEnums(LastSwing, (byte)Combat.SwingEnd.Released);
            if (r.Failed || !r.Check(HasRiders())) return;
        }
        if (r.Failed || !r.Expect(SaveFormat.TagRegen)) return;
        r.ReadArray(LastDamagedTick);
        r.ReadArray(RegenAccum);
        Statuses.ReadRegenFrom(r, statuses);
        if (r.Failed) return;
        // M8-1: the forest part is there exactly when this data has a faction with the bonus; a save whose part disagrees
        // with the data meets a tag it does not expect (FRST, or the ledger's LEDR) and is refused Malformed.
        if (Forest != null)
        {
            Forest.ReadFrom(r);
            if (r.Failed) return;
        }
        // M8-2: likewise the stand-still part (STIL), exactly when this data has a unit type with the field.
        if (Still != null)
        {
            Still.ReadFrom(r);
            if (r.Failed) return;
        }

        int live = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (!r.Check(QueueCount[i] >= 0 && QueueCount[i] <= OrderConstants.QueueCapacity)) return;
            if (!Alive[i])
            {
                // BUG-1165: freeing a slot clears both (UnitStore.Free), so a free slot carrying either is forged. BUG-1220:
                // and its statuses (StatusStore.Clear), so a free slot holding an entry is forged too.
                if (!r.Check(LastDamagedTick[i] == -1 && RegenAccum[i] == 0 && Statuses.Count[i] == 0)) return;
                // M6-S18: and the riders.
                if (!r.Check(!QueuedGather[i] && LastSwing[i] == Combat.SwingEnd.None)) return;
                // M8-1: freeing clears the forest state too.
                if (Forest != null && !r.Check(Forest.LastAttackTick[i] == -1 && Forest.Held[i] == 0)) return;
                if (Still != null && !r.Check(!Still.HasState(i))) return; // M8-2: freeing clears it too
                continue;
            }
            live++;
            if (!r.Check((uint)Owner[i] < (uint)players && (uint)TypeId[i] < (uint)unitTypes)) return;
            // M6-S18 (BUG-1490): the bit is set only on a gather loop with an order queued behind it, and cleared with either.
            if (!r.Check(!QueuedGather[i] || (GatherNode[i].Generation != 0 && QueueCount[i] > 0))) return;
            // M7-1: a fraction of a hit point, and (BUG-1165) a tick that has been: none, or at most the save's own.
            if (!r.Check(RegenAccum[i] >= 0 && RegenAccum[i] < Combat.CombatConstants.RegenFixedOne && LastDamagedTick[i] >= -1 && LastDamagedTick[i] <= tick)) return;
            // M8-1: likewise the last landed attack; held is 0 or 1 (the world checks it against the faction and the entries).
            if (Forest != null && !r.Check(Forest.LastAttackTick[i] >= -1 && Forest.LastAttackTick[i] <= tick && Forest.Held[i] <= 1)) return;
            // M8-2: likewise each of the stand-still ticks; held is 0 or 1 (the world checks the type and the entries).
            if (Still != null && !r.Check(Still.MovedTick[i] >= -1 && Still.MovedTick[i] <= tick && Still.LastAttackTick[i] >= -1
                && Still.LastAttackTick[i] <= tick && Still.LastHurtTick[i] >= -1 && Still.LastHurtTick[i] <= tick && Still.Held[i] <= 1)) return;
        }
        if (!r.Check(live == Capacity - _freeCount)) return;
        for (int k = 0; k < _freeCount; k++)
            if (!r.Check((uint)_freeList[k] < (uint)Capacity && !Alive[_freeList[k]])) return;
    }
}
