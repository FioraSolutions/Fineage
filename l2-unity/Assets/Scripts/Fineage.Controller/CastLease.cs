using UnityEngine;

/// <summary>
/// The gameplay side of a local cast (#2226, skill-flow step 5): "a cast is in progress", and with it the move lock.
/// It is NOT the animation track. The animation hold (<see cref="AnimChannel"/>) is presentation and ends with the
/// run (completed, preempted, watchdog); the cast lease ends only when the server says so:
/// <list type="bullet">
/// <item>its deadline passes — <c>MagicSkillUse.CastTime</c>, the whole cast the zone keeps the caster casting for: Mobius
/// <c>skillTime</c> = hit + cool, cast-speed scaled (Creature.java:1809-1815), broadcast in <c>MagicSkillUse</c> :1943 and
/// the end of <c>_castInterruptTime</c> :1856. It is NOT <c>HitTime</c>: that is the hit moment, before the aftercast;</item>
/// <item>an authoritative cancel for its owner: <c>MagicSkillCanceled</c>, Escape abort, stun, sit, death, despawn
/// (<see cref="End"/>);</item>
/// <item>a genuinely new <c>MagicSkillUse</c> of the local caster replaces it (<see cref="Begin"/>).</item>
/// </list>
/// A run that hangs, or is cut by the watchdog, therefore cannot keep the hero rooted past the server's cast, and a run
/// that ends early cannot free the hero before it.
/// </summary>
public static class CastLease
{
    static int _owner;
    static double _deadline;

    static double Now => Time.realtimeSinceStartupAsDouble;

    /// <summary>True while a cast lease is live (owned and before the server deadline).</summary>
    public static bool IsHeld => _owner != 0 && Now < _deadline;

    /// <summary>True while <paramref name="objectId"/> owns the live cast lease.</summary>
    public static bool IsHeldBy(int objectId) => IsHeld && _owner == objectId;

    /// <summary>
    /// A new <c>MagicSkillUse</c> of <paramref name="objectId"/>: it replaces any previous lease. A cast the server
    /// gives no cast time (castTimeMs &lt;= 0) holds nothing, but still ends the previous one — it is a new cast.
    /// </summary>
    public static void Begin(int objectId, int castTimeMs)
    {
        if (objectId == 0)
            throw new System.ArgumentException("[CastLease] begin without a caster objectId (castTimeMs=" + castTimeMs + ")");
        if (castTimeMs <= 0)
        {
            Clear();
            return;
        }

        _owner = objectId;
        _deadline = Now + castTimeMs / 1000.0;
    }

    /// <summary>Authoritative end of <paramref name="objectId"/>'s cast. A cancel for another caster is not ours.</summary>
    /// <returns>true when this call ended a live lease.</returns>
    public static bool End(int objectId)
    {
        if (!IsHeldBy(objectId))
            return false;
        Clear();
        return true;
    }

    /// <summary>Drops the lease whoever owns it. Production caller: <see cref="MagicSkillPresentation.EndSession"/> (<c>NetSession.OnDestroy</c>).</summary>
    public static void Clear()
    {
        _owner = 0;
        _deadline = 0;
    }
}
