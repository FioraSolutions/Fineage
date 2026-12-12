/// <summary>
/// UE2 emitter lifetime rules, as the Interlude emitters use them.
///
/// Two independent questions decide how long a stream runs and whether dead slots come back:
/// <list type="bullet">
/// <item>does the emitter have a cast window at all (NSkillProjectile / retriggerable part = no
/// window; its host destroys it), and</item>
/// <item>is this stream meant to recycle slots for a whole trip (flight trail with an authored
/// lifetime far shorter than the trip) or to play its UC burst once?</item>
/// </list>
/// A cast-window burst never respawns: the window itself is the gate. A host-owned emitter has
/// no window, so RespawnDeadParticles (the UC flag) decides — unless the prefab was baked as a
/// flight trail, where recycling is the point.
/// </summary>
public static class EmitterLifetimePolicy
{
    /// <summary>Slot recycling for a cast-window part (fixed bursts only ever play once).</summary>
    public static bool RespawnsInCastWindow(bool hasFixedDuration, bool authoredRespawn) =>
        !hasFixedDuration && authoredRespawn;

    /// <summary>
    /// Slot recycling for a host-owned part: no emission window, so the authored UC flag decides,
    /// plus trail recycling for a prefab baked as a flight trail or bound explicitly as one.
    /// </summary>
    public static bool RespawnsInHostOwnedEmission(
        bool authoredRespawn,
        bool hostOwnedAtPrefab,
        bool explicitSlotRecycle) =>
        hostOwnedAtPrefab || explicitSlotRecycle || authoredRespawn;
}
