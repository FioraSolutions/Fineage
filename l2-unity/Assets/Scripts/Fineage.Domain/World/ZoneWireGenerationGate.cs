/// <summary>
/// CL-4b (#2758): classify wire <see cref="EntityGeneration"/> against <see cref="ZoneWireEntityRegistry"/>
/// before mutating world state. Pure domain; callers log drops in the net apply layer.
/// </summary>
public static class ZoneWireGenerationGate
{
    public enum Relation
    {
        InvalidObjectId,
        ZeroGeneration,
        NoSlot,
        Stale,
        /// <summary>Wire generation matches the slot but the entity is not occupied (post-despawn).</summary>
        Despawned,
        Current,
        Newer,
    }

    public static Relation Classify(int objectId, uint wireGeneration)
    {
        if (objectId <= 0)
            return Relation.InvalidObjectId;
        if (wireGeneration == 0)
            return Relation.ZeroGeneration;
        if (!ZoneWireEntityRegistry.TryGetSlotWireGeneration(objectId, out uint current))
            return Relation.NoSlot;
        if (wireGeneration == current)
        {
            return ZoneWireEntityRegistry.TryGetSlotOccupied(objectId, out bool occupied) && occupied
                ? Relation.Current
                : Relation.Despawned;
        }

        return wireGeneration < current ? Relation.Stale : Relation.Newer;
    }

    /// <summary>Movement, combat, vitals deltas: apply only when generation matches the occupied registry row.</summary>
    public static bool AllowsEntityDelta(int objectId, uint wireGeneration) =>
        Classify(objectId, wireGeneration) == Relation.Current;

    /// <summary>EntitySpawn / enter-view: generation must be non-zero before any apply.</summary>
    public static bool RejectsSpawn(uint wireGeneration) => wireGeneration == 0;

    /// <summary>EntityDespawn delete-object apply: only when generation matches.</summary>
    public static bool AllowsDespawnWorldDelete(int objectId, uint wireGeneration) =>
        Classify(objectId, wireGeneration) == Relation.Current;

    /// <summary>
    /// Presence refresh rows (UserInfo, PlayerStats, DropItem): stale drops; current/newer/no-slot may
    /// <see cref="ZoneWireEntityRegistry.NoteWirePresence"/> then apply. Zero generation never refreshes.
    /// </summary>
    public static bool AllowsPresenceRefresh(int objectId, uint wireGeneration)
    {
        Relation rel = Classify(objectId, wireGeneration);
        return rel == Relation.Current || rel == Relation.Newer || rel == Relation.NoSlot || rel == Relation.Despawned;
    }

    /// <summary>
    /// Self-only sheet (PlayerStats, UserInfo, EtcStatusUpdate): when generation is missing, apply only if
    /// the registry has no row yet for this session object id (enter-world ordering).
    /// </summary>
    public static bool AllowsSelfSheetWithoutGeneration(int objectId, int sessionObjectId) =>
        objectId > 0
        && objectId == sessionObjectId
        && !ZoneWireEntityRegistry.HasSlot(objectId);

    /// <summary>Splash / secondary targets without per-row generation: require an occupied current handle.</summary>
    public static bool AllowsAttackSplashTarget(int targetObjectId) =>
        targetObjectId > 0 && ZoneWireEntityRegistry.TryGetCurrentHandle(targetObjectId, out _);

    /// <summary>
    /// Primary target not current (#2758): attacker swing only — no wire target id (avoids retargeting a
    /// reused object id), no damage, and no miss flag (the server did not report a miss).
    /// </summary>
    public static void ResolveAttackPrimaryTargetPresentation(
        int wireTargetId,
        int damage,
        int flags,
        bool targetCurrent,
        out int applyTargetId,
        out int appliedDamage,
        out int appliedFlags)
    {
        if (targetCurrent)
        {
            applyTargetId = wireTargetId;
            appliedDamage = damage;
            appliedFlags = flags;
            return;
        }

        applyTargetId = 0;
        appliedDamage = 0;
        appliedFlags = flags & ~0x80;
    }
}