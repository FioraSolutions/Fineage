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
    /// <summary>
    /// One lease per caster (#2226 5b S5): every caster's MagicSkillUse — the hero's, another player's, an NPC's — opens its
    /// own lease, addressed by the objectId the server casts as. Value: the server deadline.
    /// </summary>
    static readonly System.Collections.Generic.Dictionary<int, double> _deadlines = new System.Collections.Generic.Dictionary<int, double>();

    static double Now => Time.realtimeSinceStartupAsDouble;

    /// <summary>True while any caster's lease is live (before its server deadline).</summary>
    public static bool IsHeld
    {
        get
        {
            double now = Now;
            foreach (double deadline in _deadlines.Values)
            {
                if (now < deadline)
                    return true;
            }
            return false;
        }
    }

    /// <summary>True while <paramref name="objectId"/>'s own cast lease is live.</summary>
    public static bool IsHeldBy(int objectId) => _deadlines.TryGetValue(objectId, out double deadline) && Now < deadline;

    /// <summary>
    /// A new <c>MagicSkillUse</c> of <paramref name="objectId"/>: it replaces that caster's previous lease (other casters'
    /// leases are theirs). A cast the server gives no cast time (castTimeMs &lt;= 0) holds nothing, but still ends that
    /// caster's previous one — it is a new cast.
    /// </summary>
    public static void Begin(int objectId, int castTimeMs)
    {
        EntityHandle.RequireObjectId(objectId, "cast lease castTimeMs=" + castTimeMs);
        PruneExpired();
        if (castTimeMs <= 0)
        {
            _deadlines.Remove(objectId);
            return;
        }

        _deadlines[objectId] = Now + castTimeMs / 1000.0;
    }

    static readonly System.Collections.Generic.List<int> _expired = new System.Collections.Generic.List<int>();

    /// <summary>
    /// Drops the leases whose server deadline has passed. A caster that vanished without an authoritative end leaves one behind;
    /// every despawn goes through MagicSkillPresentation.ReleaseCaster (BaseAnimationManager.RetirePawn), so this only bounds
    /// the table, it never ends a live cast.
    /// </summary>
    static void PruneExpired()
    {
        double now = Now;
        _expired.Clear();
        foreach (System.Collections.Generic.KeyValuePair<int, double> lease in _deadlines)
        {
            if (now >= lease.Value)
                _expired.Add(lease.Key);
        }
        foreach (int objectId in _expired)
            _deadlines.Remove(objectId);
    }

    /// <summary>Authoritative end of <paramref name="objectId"/>'s cast. Another caster's lease is not touched.</summary>
    /// <returns>true when this call ended a live lease.</returns>
    public static bool End(int objectId)
    {
        bool live = IsHeldBy(objectId);
        _deadlines.Remove(objectId);
        return live;
    }

    /// <summary>Drops every caster's lease. Production caller: <see cref="MagicSkillPresentation.EndSession"/> (<c>NetSession.OnDestroy</c>).</summary>
    public static void Clear()
    {
        _deadlines.Clear();
    }
}
