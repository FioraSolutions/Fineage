using System.Collections.Generic;

/// <summary>
/// Exclusive presentation channels of each pawn (#2226 5b S5: one slot per pawn generation, no local-player slot).
/// Mobius keeps cast, combat stance, and social independent — we only need mutual exclusion
/// where Unity has one Animator: a lower channel must not CrossFade over a higher one.
/// </summary>
public static class AnimChannel
{
    public enum Kind
    {
        None = 0,
        Social = 1,
        CombatSwing = 2,
        Cast = 3,
    }

    /// <summary>
    /// One hold of one channel. The slot is global, so "is Cast held?" cannot tell two casts — or two
    /// entities' casts — apart: the run that is ending is not always the run that opened the slot (a
    /// newer cast replaced it). Every <see cref="Begin"/> stamps a new generation and records the
    /// owner, so a holder may release only while its own stamp is still current. A default handle owns
    /// nothing, so it can never release anyone else's hold.
    /// </summary>
    public readonly struct Handle
    {
        internal Handle(Kind kind, EntityHandle entity, int generation, long runId)
        {
            Kind = kind;
            Entity = entity;
            Generation = generation;
            RunId = runId;
        }

        public Kind Kind { get; }

        /// <summary>
        /// The pawn generation this hold belongs to (objectId + registration generation, #2226 5b): the pawn whose cast
        /// opened it. A respawn of the same objectId is another entity, so it never owns, claims or ends this hold.
        /// </summary>
        public EntityHandle Entity { get; }

        /// <summary>The objectId of <see cref="Entity"/>.</summary>
        public int ObjectId => Entity.ObjectId;

        /// <summary>False for a handle that owns no slot (kind was free, or a lower channel was refused).</summary>
        public bool HasOwner => Generation >= 1;

        internal int Generation { get; }

        /// <summary>
        /// The skill run that claimed this hold (<see cref="Claim"/>), 0 for the presentation hold
        /// from <see cref="Begin"/>. Two runs of one entity under one hold are told apart by it: only
        /// the latest claimant's handle is current.
        /// </summary>
        public long RunId { get; }

        /// <summary>
        /// True when both handles are the same hold: same kind, owner, channel generation and claiming run. The
        /// generation is what tells two casts of one pawn apart, so a hold a newer cast opened is never "the same".
        /// </summary>
        public bool SameHold(in Handle other)
        {
            return Kind == other.Kind
                && Entity.Equals(other.Entity)
                && Generation == other.Generation
                && RunId == other.RunId;
        }
    }

    /// <summary>
    /// One pawn generation's channel (#2226 5b S5): every pawn — the hero, other players, NPCs — has its own slot, keyed by
    /// its <see cref="EntityHandle"/>, so one pawn's cast never blocks or replaces another's. No local-player slot.
    /// </summary>
    sealed class Slot
    {
        public Kind Held;
        public int Generation;
        public long RunId;
    }

    static readonly Dictionary<EntityHandle, Slot> _slots = new Dictionary<EntityHandle, Slot>();
    static int _generation;

    /// <summary>True while any pawn holds <paramref name="kind"/>.</summary>
    public static bool IsHeld(Kind kind)
    {
        foreach (Slot slot in _slots.Values)
        {
            if (slot.Held == kind)
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when <paramref name="kind"/> is held by any generation of <paramref name="objectId"/>: the address an
    /// authoritative release uses (cancel, pose, despawn of that objectId). Ownership itself is the exact pawn generation
    /// (<see cref="Handle.Entity"/>): only that generation's hold can be claimed, be current, or end.
    /// </summary>
    public static bool IsHeldBy(Kind kind, int objectId)
    {
        foreach (KeyValuePair<EntityHandle, Slot> pair in _slots)
        {
            if (pair.Key.ObjectId == objectId && pair.Value.Held == kind)
                return true;
        }
        return false;
    }

    /// <summary>True if <paramref name="kind"/> may CrossFade now on <paramref name="objectId"/> (equal or higher than what that pawn holds).</summary>
    public static bool CanPlay(Kind kind, int objectId)
    {
        foreach (KeyValuePair<EntityHandle, Slot> pair in _slots)
        {
            if (pair.Key.ObjectId == objectId && (int)kind < (int)pair.Value.Held)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Takes the slot of the pawn generation <paramref name="entity"/> and returns the hold that now owns it. A hold
    /// without a pawn is refused by the one caster check (<see cref="EntityHandle.RequireObjectId"/>).
    /// </summary>
    public static Handle Begin(Kind kind, EntityHandle entity)
    {
        EntityHandle.RequireObjectId(entity.ObjectId, "animation channel " + kind);
        if (_slots.TryGetValue(entity, out Slot slot) && (int)kind < (int)slot.Held)
        {
            // A lower channel did not take this pawn's slot: hand out a handle that owns nothing.
            return new Handle(kind, entity, 0, 0);
        }

        if (slot == null)
        {
            _slots.Clear(); // RED-PROOF: back to one global slot
            slot = new Slot();
            _slots[entity] = slot;
        }
        slot.Held = kind;
        slot.Generation = ++_generation;
        slot.RunId = 0;
        return new Handle(kind, entity, slot.Generation, 0);
    }

    /// <summary>
    /// Run <paramref name="runId"/> claims <paramref name="castHold"/> — the exact hold its own cast opened
    /// (<see cref="Begin"/> in <c>MagicSkillPresentation.OpenCast</c>, carried by that cast's MagicSkillUse) — so it can
    /// release exactly that hold later. Refused (a handle that owns nothing) unless the hold is still current on its pawn
    /// and is unclaimed or claimed by <paramref name="preemptedRunId"/> — the run this one just preempted
    /// (<c>TrackOwnerRegistry.BeginRun</c>). The preempted run's handle goes stale. A default hold claims nothing.
    /// </summary>
    public static Handle Claim(in Handle castHold, long runId, long preemptedRunId)
    {
        if (!castHold.HasOwner
            || !_slots.TryGetValue(castHold.Entity, out Slot slot)
            || slot.Held != castHold.Kind
            || slot.Generation != castHold.Generation
            || (slot.RunId != 0 && slot.RunId != preemptedRunId))
            return new Handle(Kind.None, castHold.Entity, 0, runId);

        slot.RunId = runId;
        return new Handle(castHold.Kind, castHold.Entity, slot.Generation, runId);
    }

    /// <summary>True while this exact hold still owns its pawn's slot.</summary>
    public static bool IsCurrent(in Handle handle)
    {
        return handle.HasOwner
            && _slots.TryGetValue(handle.Entity, out Slot slot)
            && slot.Held == handle.Kind
            && slot.Generation == handle.Generation
            && slot.RunId == handle.RunId;
    }

    /// <summary>
    /// Releases the pawn's slot only if <paramref name="handle"/> is still its current holder. A stale or foreign handle
    /// is a no-op, never an error: the newer hold owns the channel.
    /// </summary>
    /// <returns>true when this call released the slot; false when another hold owns it.</returns>
    public static bool End(in Handle handle)
    {
        if (!IsCurrent(handle))
            return false;
        _slots.Remove(handle.Entity);
        return true;
    }

    /// <summary>
    /// Drops every slot of <paramref name="objectId"/> (any generation) regardless of who holds it: an authoritative cancel
    /// of that pawn's cast, a pose that interrupts any channel, a despawn. Other pawns' slots are untouched. A run releases
    /// its own hold through <see cref="End(in Handle)"/> instead.
    /// </summary>
    public static void ClearPawn(int objectId)
    {
        var keys = new List<EntityHandle>();
        foreach (EntityHandle key in _slots.Keys)
        {
            if (key.ObjectId == objectId)
                keys.Add(key);
        }
        foreach (EntityHandle key in keys)
            _slots.Remove(key);
    }

    /// <summary>Drops every pawn's slot: the end of a net session (<c>MagicSkillPresentation.EndSession</c>).</summary>
    public static void Clear()
    {
        _slots.Clear();
    }
}
