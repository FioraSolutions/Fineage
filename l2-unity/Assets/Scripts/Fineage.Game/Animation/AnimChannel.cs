/// <summary>
/// Exclusive presentation channels for the local player.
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
        internal Handle(Kind kind, int objectId, int generation)
        {
            Kind = kind;
            ObjectId = objectId;
            Generation = generation;
        }

        public Kind Kind { get; }

        /// <summary>The entity this hold belongs to: the owner of the run that took it.</summary>
        public int ObjectId { get; }

        /// <summary>False for a handle that owns no slot (kind was free, or a lower channel was refused).</summary>
        public bool HasOwner => Generation >= 1;

        internal int Generation { get; }
    }

    static Kind _held = Kind.None;
    static int _ownerObjectId;
    static int _generation;

    internal static Kind Held => _held;

    /// <summary>The entity that owns the held channel, or 0 when nothing is held.</summary>
    internal static int OwnerObjectId => _ownerObjectId;

    public static bool IsHeld(Kind kind) => _held == kind;

    public static bool IsHeldBy(Kind kind, int objectId) =>
        _held == kind && _ownerObjectId == objectId;

    /// <summary>True if <paramref name="kind"/> may CrossFade now (equal or higher than held).</summary>
    public static bool CanPlay(Kind kind)
    {
        return (int)kind >= (int)_held;
    }

    /// <summary>Takes the slot for <paramref name="objectId"/> and returns the hold that now owns it.</summary>
    public static Handle Begin(Kind kind, int objectId)
    {
        if ((int)kind < (int)_held)
        {
            // A lower channel did not take the slot: hand out a handle that owns nothing.
            return new Handle(kind, objectId, 0);
        }

        _held = kind;
        _ownerObjectId = objectId;
        _generation++;
        return new Handle(kind, objectId, _generation);
    }

    /// <summary>
    /// The hold that <paramref name="objectId"/> owns right now — what a run takes so it can release
    /// exactly that hold later, without touching a newer one. Owns nothing when the kind is free or
    /// belongs to another entity.
    /// </summary>
    public static Handle Capture(Kind kind, int objectId)
    {
        return IsHeldBy(kind, objectId)
            ? new Handle(kind, objectId, _generation)
            : new Handle(Kind.None, objectId, 0);
    }

    /// <summary>True while this exact hold still owns the slot.</summary>
    public static bool IsCurrent(in Handle handle)
    {
        return handle.HasOwner
            && _held == handle.Kind
            && _ownerObjectId == handle.ObjectId
            && _generation == handle.Generation;
    }

    /// <summary>
    /// Releases the slot only if <paramref name="handle"/> is still the current holder. A stale or
    /// foreign handle is a no-op, never an error: the newer hold owns the channel.
    /// </summary>
    /// <returns>true when this call released the slot; false when another hold owns it.</returns>
    public static bool End(in Handle handle)
    {
        if (!IsCurrent(handle))
            return false;
        Clear();
        return true;
    }

    /// <summary>
    /// Drops the slot regardless of who holds it: an authoritative cancel of that entity's cast, a
    /// pose that interrupts any channel, a despawn, or a disconnect. This is "this pawn has no
    /// presentation channel at all", not "this cast phase ended" — a run releases its own hold
    /// through <see cref="End(in Handle)"/> instead.
    /// </summary>
    public static void Clear()
    {
        _held = Kind.None;
        _ownerObjectId = 0;
        _generation++;
    }
}
